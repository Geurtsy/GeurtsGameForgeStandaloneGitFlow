// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

public sealed partial class ReviewWorkflow
{
    /// <summary>Dispatches only the exact persisted approved action through the inherited one-active-writing attempt.</summary>
    public async Task ExecuteAsync(QueueAttempt attempt, CancellationToken cancellationToken)
    {
        var operation = Record<ReviewOperation>("operations", attempt.OperationIdentifier, value => value.Identifier);
        if (operation.TaskIdentifier != attempt.TaskIdentifier || operation.State != "APPROVED" || attempt.ExecutionKind != "review") throw new IOException("Stale, duplicate or mismatched review dispatch.");
        using var gate = journal.AcquireLease(attempt.Snapshot.Repository);
        SaveOperation(attempt, operation with { State = "DISPATCH_INTENT" });
        TestBoundary?.Invoke("review_dispatch_intent");
        switch (operation.Action)
        {
            case "prepare": await PrepareCandidateAsync(attempt, operation, gate, cancellationToken); break;
            case "validate": await ValidateCandidateAsync(attempt, operation, cancellationToken); break;
            case "publish": await PublishLocallyAsync(attempt, operation, cancellationToken); break;
            case "integrate": await IntegrateAsync(attempt, operation, cancellationToken); break;
            default: throw new IOException("Unsupported review operation; no effect dispatched.");
        }
        Changed?.Invoke();
    }

    /// <summary>Persists a logical operation observation before result publication or any next side effect.</summary>
    private void SaveOperation(QueueAttempt attempt, ReviewOperation operation) => store.AppendReview("operations", operation.Identifier, attempt.TaskIdentifier,
        operation with { Attempt = attempt.Identifier, UpdatedAt = DateTimeOffset.UtcNow }, attempt);

    /// <summary>Publishes a non-integration stage only after its immutable outcome is durable, then releases eligible writer capacity.</summary>
    private void CompleteReviewStage(QueueAttempt attempt, string state, string detail, string evidence, bool recovery = false)
    {
        var operation = Record<ReviewOperation>("operations", attempt.OperationIdentifier, value => value.Identifier);
        SaveOperation(attempt, operation with { State = state, Detail = detail });
        store.Finish(attempt, "AWAITING_REVIEW", detail, evidence, recovery);
    }

    /// <summary>Reconciles actual owned jobs, candidate objects and authoritative refs without resending an effect.</summary>
    public async Task ReconcileAsync(QueueAttempt attempt, CancellationToken cancellationToken)
    {
        if (store.Processes(attempt.Identifier).Any(value => !OwnedChildProcess.IsStopped(value))) throw new IOException("Owned review process may still be running; retain capacity.");
        using var gate = journal.AcquireLease(attempt.Snapshot.Repository);
        var operation = Record<ReviewOperation>("operations", attempt.OperationIdentifier, value => value.Identifier);
        if (operation.State == "APPROVED") { CompleteReviewStage(attempt, "NOT_SENT", "No review dispatch intent was committed; renew the explicit action", operation.Identifier, true); return; }
        if (operation.Action == "prepare")
        {
            var plan = Record<CandidatePlan>("candidate_plans", operation.Subject, value => value.Identifier);
            await operations.ReconcileWithinGateAsync(plan.Source.Repository, preferences, gate, cancellationToken);
            var known = journal.Read(plan.Source.Repository).SingleOrDefault(value => value.Plan.Identifier == plan.WorktreePlan.Identifier);
            if (known?.State == "FAILED_NO_CHANGE" || known is null) { CompleteReviewStage(attempt, "NO_PREPARATION_EFFECT", "No prepared workspace effect proven; new approval required", operation.Identifier, true); return; }
            CheckCandidateReservation(plan);
            if (known.State != "SUCCEEDED") throw new IOException("Candidate preparation journal remains unresolved; no replay.");
            var identity = await operations.IdentityAsync(plan.Workspace, preferences, cancellationToken);
            if (OperationJournal.Canonical(identity.CommonDirectory) != OperationJournal.Canonical(plan.Source.Repository.CommonDirectory)) throw new IOException("Candidate workspace identity changed.");
            var changes = await git.InspectAsync(new("reconcile", "Candidate recovery", plan.Workspace), preferences, cancellationToken);
            if (changes.Changes.Count != 0 || changes.Commit == plan.Destination.Target && plan.Source.Head != plan.Destination.Target)
            {
                store.AppendReview("candidates", plan.Identifier, attempt.TaskIdentifier, new IntegrationCandidate(plan.Identifier, plan, "REPAIR_REQUIRED", Detail: "Workspace retained; merge incomplete/conflicted. Repair explicitly, then adopt a new identity and revalidate.", Attempt: attempt.Identifier), attempt);
                CompleteReviewStage(attempt, "WORKSPACE_RETAINED", "Partial/conflicted candidate retained. No merge replay or automatic abort", plan.Identifier, true); return;
            }
            await SavePreparedCandidateAsync(attempt, plan, identity, cancellationToken); return;
        }
        if (operation.Action == "validate")
        {
            var final = store.ReviewRecords<ValidationEvidence>("validations", attempt.TaskIdentifier).LastOrDefault(value => value.Attempt == attempt.Identifier && value.EndedAt is not null && value.State != "Running");
            if (final is not null)
            {
                if (final.State == "Passed")
                {
                    var candidate = Record<IntegrationCandidate>("candidates", final.Candidate, value => value.Identifier);
                    var consent = Record<ValidationConsent>("validation_consents", final.Consent, value => value.Identifier);
                    await CheckCandidateAsync(candidate, cancellationToken, consent.Profile.WriteDirectories);
                    if (final.Policy != PolicyIdentity(candidate, consent.Profile) || !File.Exists(final.Report) || CodexAdapter.Hash(await File.ReadAllBytesAsync(final.Report, cancellationToken)) != final.ReportIdentity) throw new IOException("Persisted validation report is missing/stale; retain recovery barrier.");
                }
                store.ReviewProjection(attempt, validation: final.State);
                CompleteReviewStage(attempt, "VALIDATION_RECONCILED", "Known completed validation evidence preserved: " + final.State + "; no command replay", final.Identifier, true); return;
            }
            foreach (var validation in store.ReviewRecords<ValidationEvidence>("validations", attempt.TaskIdentifier).Where(value => value.Attempt == attempt.Identifier && value.State == "Running"))
                store.AppendReview("validations", validation.Identifier, attempt.TaskIdentifier, validation with { State = "Blocked", Detail = "Interrupted validation; partial reports retained and never reused as a pass", EndedAt = DateTimeOffset.UtcNow }, attempt);
            store.ReviewProjection(attempt, validation: "Blocked");
            CompleteReviewStage(attempt, "VALIDATION_RECONCILED", "Owned validation stopped; inspect interrupted evidence and explicitly authorize a fresh run", operation.Identifier, true); return;
        }
        if (operation.Action == "publish")
        {
            var publication = Record<PublicationConsent>("publication_consents", operation.Subject, value => value.Identifier);
            await CheckDestinationAsync(publication.Destination, false, cancellationToken);
            var present = await git.RunAsync(publication.Destination.Root, preferences, ["cat-file", "-e", publication.Commit + "^{commit}"], cancellationToken, new(SensitiveOutput: true));
            CompleteReviewStage(attempt, "TRANSFER_OBSERVED", present.ExitCode == 0 ? "Candidate objects observed locally; authorship uncertain; target integration not inferred" : "Candidate transfer incomplete/unavailable; no replay or target update", operation.Identifier, true); return;
        }
        if (operation.Action == "integrate")
        {
            if (operation.State == "DISPATCH_INTENT") { CompleteReviewStage(attempt, "NOT_SENT", "Integration preflight failed before target-send intent; renew stale review, no target effect dispatched", operation.Identifier, true); return; }
            var approval = Record<IntegrationApproval>("integration_approvals", operation.Subject, value => value.Identifier);
            var candidate = Record<IntegrationCandidate>("candidates", approval.Candidate, value => value.Identifier);
            var actual = await CheckDestinationAsync(approval.Destination, false, cancellationToken);
            var evidence = Record<ValidationEvidence>("validations", approval.Validation, value => value.Identifier);
            if (evidence.State != "Passed" || evidence.Commit != approval.Commit || evidence.Tree != approval.Tree || evidence.Policy != approval.Policy || !File.Exists(evidence.Report) || CodexAdapter.Hash(await File.ReadAllBytesAsync(evidence.Report, cancellationToken)) != evidence.ReportIdentity) throw new IOException("Historic approved validation evidence unavailable or changed; retain recovery barrier.");
            if (actual.Target == approval.Commit || await AncestorAsync(actual.Root, approval.Commit, actual.Target, cancellationToken))
            {
                SaveOperation(attempt, operation with { State = "OBSERVED_INTEGRATED", Before = approval.Destination.Target, After = actual.Target, Detail = "Candidate present in authoritative history; this operation's authorship may be unknown. No replay." });
                store.ReviewProjection(attempt, integration: "Integrated", commit: candidate.Commit, destination: approval.Destination);
                store.Finish(attempt, "SUCCEEDED", "Observed approved validated candidate in authoritative history; current tip " + actual.Target + "; no replay, authorship unknown", operation.Identifier, true); return;
            }
            SaveOperation(attempt, operation with { State = "UNKNOWN", Before = approval.Destination.Target, After = actual.Target, Detail = "No current integration proof; historical outcome uncertain, no automatic retry" });
            store.Finish(attempt, "BLOCKED", actual.Target == approval.Destination.Target ? "Target still T; request outcome uncertain. Inspect and renew review before any deliberate retry; no replay" : "Target unrelated/rewound or unavailable; retain evidence and reconcile manually", operation.Identifier, true); return;
        }
        throw new IOException("Unknown review operation; no recovery guess.");
    }

    /// <summary>Verifies actual integrated reachability and rejects silently rebasing a frozen successor after dependency integration.</summary>
    public async Task CheckDependenciesAsync(QueueTask task, CancellationToken cancellationToken)
    {
        foreach (var edge in task.Dependencies ?? [])
        {
            var predecessor = store.Task(edge.Predecessor); if (predecessor.Kind != "implementation") continue;
            if (predecessor.State != "SUCCEEDED" || predecessor.Integration != "Integrated" || predecessor.Revision != edge.Revision || predecessor.IntegratedCommit.Length == 0) throw new IOException("Waiting for exact integrated predecessor revision.");
            var tip = (await ReadAsync(predecessor.IntegrationDestination, ["show-ref", "--verify", "--hash", predecessor.IntegrationReference], cancellationToken)).Trim();
            if (!await AncestorAsync(predecessor.IntegrationDestination, predecessor.IntegratedCommit, tip, cancellationToken)) throw new IOException("Integrated predecessor was rewound/unrelated; current dependency base is stale.");
            if (task.Kind is "implementation" or "prepare_worktree")
            {
                var frozen = task.AgentConsent?.BaseCommit ?? task.Approval?.BaseCommit ?? task.BaseRevision;
                var resolved = (await ReadAsync(task.Repository.Root, ["rev-parse", "--verify", "--end-of-options", frozen + "^{commit}"], cancellationToken)).Trim();
                if (!await AncestorAsync(task.Repository.Root, predecessor.IntegratedCommit, resolved, cancellationToken)) throw new IOException("Integrated predecessor advanced the base; explicitly replan/reapprove successor workspace and consent.");
            }
        }
    }
}
