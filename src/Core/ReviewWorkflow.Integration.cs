// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

public sealed partial class ReviewWorkflow
{
    /// <summary>Stores one manual requirement's explicit evidence without rewriting automated pass/fail or enabling dispatch.</summary>
    public void AcceptManual(string candidateIdentifier, string policy, string requirement, string evidence, bool confirmed)
    {
        var candidate = Record<IntegrationCandidate>("candidates", candidateIdentifier, value => value.Identifier);
        var validation = store.ReviewRecords<ValidationEvidence>("validations", candidate.Plan.Source.TaskIdentifier).LastOrDefault(value => value.Candidate == candidateIdentifier) ?? throw new IOException("Required check not run.");
        var consent = Record<ValidationConsent>("validation_consents", validation.Consent, value => value.Identifier);
        if (!confirmed || policy != validation.Policy || !consent.Profile.ManualRequirements.Contains(requirement) || string.IsNullOrWhiteSpace(evidence) || evidence.Length > 4000) throw new IOException("Supply explicit candidate/policy-bound evidence for the declared manual requirement.");
        var value = new ManualAcceptance(Guid.NewGuid().ToString("N"), candidateIdentifier, policy, requirement, DiagnosticLog.Redact(evidence), ReviewActor, DateTimeOffset.UtcNow);
        store.AppendReview("manual_acceptance", value.Identifier, candidate.Plan.Source.TaskIdentifier, value);
    }

    /// <summary>Previews explicit same-machine object transfer; no remote source upload or target update is implied.</summary>
    public PublicationConsent ApproveLocalPublication(string candidateIdentifier, bool confirmed)
    {
        var consent = PreviewLocalPublication(candidateIdentifier); ApprovePublication(consent, confirmed); return consent;
    }

    /// <summary>Previews exact object/endpoint/account scope without persisting consent or transferring source.</summary>
    public PublicationConsent PreviewLocalPublication(string candidateIdentifier)
    {
        var candidate = Record<IntegrationCandidate>("candidates", candidateIdentifier, value => value.Identifier);
        if (candidate.State != "PREPARED") throw new IOException("Candidate is not ready for publication review.");
        return new PublicationConsent(Guid.NewGuid().ToString("N"), candidateIdentifier, candidate.Commit, candidate.Plan.Destination, ReviewActor, DateTimeOffset.UtcNow);
    }

    /// <summary>Commits only the already displayed publication scope; final integration remains a separate approval.</summary>
    public void ApprovePublication(PublicationConsent consent, bool confirmed)
    {
        var candidate = Record<IntegrationCandidate>("candidates", consent.Candidate, value => value.Identifier);
        if (!confirmed || consent.Commit != candidate.Commit || consent.Destination != candidate.Plan.Destination || consent.Scope != "local_bare_objects_only") throw new IOException("Approve the exact disclosed local endpoint, candidate objects and current user scope first.");
        store.AppendReview("publication_consents", consent.Identifier, candidate.Plan.Source.TaskIdentifier, consent);
    }

    /// <summary>Records complete R/H/T/C/P/V approval only after required automatic/manual evidence and exact destination gates pass.</summary>
    public async Task<IntegrationApproval> ReviewIntegrationAsync(string candidateIdentifier, CancellationToken cancellationToken = default)
    {
        var candidate = Record<IntegrationCandidate>("candidates", candidateIdentifier, value => value.Identifier);
        using var gate = journal.Acquire(candidate.Plan.Source.Repository);
        var evidence = await PassingEvidenceAsync(candidate, cancellationToken);
        await CheckDestinationAsync(candidate.Plan.Destination, true, cancellationToken);
        await CheckAssetsAsync(candidate, cancellationToken);
        var manual = RequiredManual(candidate, evidence);
        return new(Guid.NewGuid().ToString("N"), candidateIdentifier, candidate.Plan.Source.Identifier, candidate.Plan.Source.Revision, candidate.Plan.Source.Head,
            candidate.Plan.Destination, candidate.Commit, candidate.Tree, evidence.Identifier, evidence.Policy, manual.Select(value => value.Identifier).ToArray(), ReviewActor, DateTimeOffset.UtcNow);
    }

    /// <summary>Persists final human approval separately from validation, publication and provider/tool consent.</summary>
    public void ApproveIntegration(IntegrationApproval approval, string confirmedCommit, bool confirmed)
    {
        var candidate = Record<IntegrationCandidate>("candidates", approval.Candidate, value => value.Identifier);
        if (!confirmed || confirmedCommit != approval.Commit || approval.Commit != candidate.Commit || approval.Tree != candidate.Tree || approval.Source != candidate.Plan.Source.Identifier || approval.Destination != candidate.Plan.Destination) throw new IOException("Confirm the exact displayed candidate C and destination action; stale approval refused.");
        store.AppendReview("integration_approvals", approval.Identifier, candidate.Plan.Source.TaskIdentifier, approval);
    }

    /// <summary>Requires the latest declared profile run to pass and verifies its fresh report still matches retained evidence.</summary>
    private async Task<ValidationEvidence> PassingEvidenceAsync(IntegrationCandidate candidate, CancellationToken cancellationToken)
    {
        var evidence = store.ReviewRecords<ValidationEvidence>("validations", candidate.Plan.Source.TaskIdentifier).LastOrDefault(value => value.Candidate == candidate.Identifier) ?? throw new IOException("Required check not run.");
        var consent = Record<ValidationConsent>("validation_consents", evidence.Consent, value => value.Identifier);
        await CheckCandidateAsync(candidate, cancellationToken, consent.Profile.WriteDirectories);
        if (!consent.Profile.Required || evidence.State != "Passed" || evidence.Commit != candidate.Commit || evidence.Tree != candidate.Tree || evidence.Policy != PolicyIdentity(candidate, consent.Profile)) throw new IOException("Required validation is failed, blocked, optional-only or stale.");
        if (!File.Exists(evidence.Report) || CodexAdapter.Hash(await File.ReadAllBytesAsync(evidence.Report, cancellationToken)) != evidence.ReportIdentity) throw new IOException("Validation evidence missing/tampered; integration refused.");
        if (!Directory.Exists(evidence.Directory) || !AgentScope.Contains(evidence.Directory, evidence.Report)) throw new IOException("Validation report escaped its owned run directory.");
        return evidence;
    }

    /// <summary>Uses current explicit manual evidence for every declared requirement, never a blanket reviewed boolean.</summary>
    private ManualAcceptance[] RequiredManual(IntegrationCandidate candidate, ValidationEvidence evidence)
    {
        var consent = Record<ValidationConsent>("validation_consents", evidence.Consent, value => value.Identifier);
        var accepted = store.ReviewRecords<ManualAcceptance>("manual_acceptance", candidate.Plan.Source.TaskIdentifier).Where(value => value.Candidate == candidate.Identifier && value.Policy == evidence.Policy).ToArray();
        return consent.Profile.ManualRequirements.Select(requirement => accepted.LastOrDefault(value => value.Requirement == requirement) ?? throw new IOException("Required manual acceptance not recorded: " + requirement)).ToArray();
    }

    /// <summary>Rejects unsupported submodule/link/LFS upload cases instead of presenting object transfer as complete asset readiness.</summary>
    private async Task CheckAssetsAsync(IntegrationCandidate candidate, CancellationToken cancellationToken)
    {
        var tree = await ReadAsync(candidate.Plan.Workspace, ["ls-tree", "-r", "-z", candidate.Commit], cancellationToken);
        if (tree.Split('\0', StringSplitOptions.RemoveEmptyEntries).Any(line => line.StartsWith("160000 ", StringComparison.Ordinal) || line.StartsWith("120000 ", StringComparison.Ordinal))) throw new IOException("Required assets unavailable: submodule/symlink candidate integration is unsupported.");
        var pointers = await git.RunAsync(candidate.Plan.Workspace, preferences, ["grep", "-I", "-l", "-z", "-F", "version https://git-lfs.github.com/spec/v1", candidate.Commit, "--"], cancellationToken, new(SensitiveOutput: true));
        if (pointers.ExitCode == 0)
        {
            var matches = pointers.StandardOutput.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            if (matches.Length > 2000) throw new IOException("Large-file readiness inspection exceeds its supported scope.");
            foreach (var blob in matches)
            {
                var size = (await ReadAsync(candidate.Plan.Workspace, ["cat-file", "-s", blob], cancellationToken)).Trim();
                if (!long.TryParse(size, out var bytes) || bytes > 1024) continue;
                var content = (await ReadAsync(candidate.Plan.Workspace, ["cat-file", "blob", blob], cancellationToken)).Replace("\r\n", "\n");
                if (System.Text.RegularExpressions.Regex.IsMatch(content, @"\Aversion https://git-lfs.github.com/spec/v1\noid sha256:[a-f0-9]{64}\nsize [0-9]+\n\z")) throw new IOException("Required large-file publication is unavailable on this local-object route. Preserve LFS hooks/cache; upload/content readiness needs a separately qualified adapter.");
            }
        }
        else if (pointers.ExitCode != 1) RepositoryOperations.Success(pointers);
    }

    /// <summary>Transfers only the exact candidate objects with explicit local consent; never pushes refs, disables upload hooks or fetches assets.</summary>
    private async Task PublishLocallyAsync(QueueAttempt attempt, ReviewOperation operation, CancellationToken cancellationToken)
    {
        var publication = Record<PublicationConsent>("publication_consents", operation.Subject, value => value.Identifier);
        var candidate = Record<IntegrationCandidate>("candidates", publication.Candidate, value => value.Identifier);
        if (candidate.Plan.Source.TaskIdentifier != attempt.TaskIdentifier) throw new IOException("Publication belongs to another task.");
        if (publication.Scope != "local_bare_objects_only" || publication.Commit != candidate.Commit || publication.Destination != candidate.Plan.Destination) throw new IOException("Source publication scope changed.");
        await CheckCandidateAsync(candidate, cancellationToken); await CheckDestinationAsync(publication.Destination, true, cancellationToken); await CheckAssetsAsync(candidate, cancellationToken);
        var trust = await operations.TrustAsync(candidate.Plan.Source.Repository, preferences, cancellationToken);
        if (trust.Summary.Split('\n').Any(line => line.StartsWith("Hook: pre-push", StringComparison.Ordinal))) throw new IOException("Local fetch transfer cannot replace required source pre-push hooks; publication route unsupported. Hook was preserved.");
        await ReadAsync(publication.Destination.Root, ["-c", "protocol.file.allow=always", "fetch", "--no-tags", "--no-write-fetch-head", "--no-auto-maintenance", "--", candidate.Plan.Source.Repository.Root, candidate.Commit], cancellationToken, true);
        await ReadAsync(publication.Destination.Root, ["cat-file", "-e", candidate.Commit + "^{commit}"], cancellationToken);
        store.ReviewProjection(attempt, integration: "Candidate objects transferred locally; target unchanged");
        CompleteReviewStage(attempt, "OBJECTS_TRANSFERRED", "Exact candidate objects transferred to approved local bare destination. Target not updated; final approval remains separate.", operation.Identifier);
    }

    /// <summary>Enforces exact T to C atomically through Git expected-old update after current policy/evidence checks and persisted send intent.</summary>
    private async Task IntegrateAsync(QueueAttempt attempt, ReviewOperation operation, CancellationToken cancellationToken)
    {
        var approval = Record<IntegrationApproval>("integration_approvals", operation.Subject, value => value.Identifier);
        var candidate = Record<IntegrationCandidate>("candidates", approval.Candidate, value => value.Identifier);
        if (candidate.Plan.Source.TaskIdentifier != attempt.TaskIdentifier || approval.Revision != attempt.Snapshot.Revision || approval.Source != candidate.Plan.Source.Identifier || approval.Head != candidate.Plan.Source.Head || approval.Destination != candidate.Plan.Destination || approval.Commit != candidate.Commit || approval.Tree != candidate.Tree || approval.Action != "integrate") throw new IOException("Integration approval identities changed.");
        var evidence = await PassingEvidenceAsync(candidate, cancellationToken);
        if (evidence.Identifier != approval.Validation || evidence.Policy != approval.Policy || !RequiredManual(candidate, evidence).Select(value => value.Identifier).SequenceEqual(approval.ManualEvidence)) throw new IOException("Validation/manual evidence changed after final review.");
        if (store.ReviewRecords<ReviewDecision>("decisions", attempt.TaskIdentifier).Any(value => value.Candidate == candidate.Identifier && value.Time > approval.Time)) throw new IOException("Review was declined or changes requested after approval.");
        await CheckDestinationAsync(approval.Destination, true, cancellationToken); await CheckAssetsAsync(candidate, cancellationToken);
        var ready = await git.RunAsync(approval.Destination.Root, preferences, ["cat-file", "-e", candidate.Commit + "^{commit}"], cancellationToken, new(SensitiveOutput: true));
        if (ready.ExitCode != 0) throw new IOException("Source upload not approved/completed: candidate objects are missing from destination.");
        if (!await AncestorAsync(approval.Destination.Root, approval.Destination.Target, approval.Commit, cancellationToken)) throw new IOException("Candidate does not preserve target history; no force update.");
        if (store.Processes(attempt.Identifier).Any(value => !OwnedChildProcess.IsStopped(value))) throw new IOException("Owned execution has not stopped.");
        cancellationToken.ThrowIfCancellationRequested();
        SaveOperation(attempt, operation with { State = "INTEGRATION_SEND_INTENT", Before = approval.Destination.Target, After = approval.Commit });
        TestBoundary?.Invoke("after_integration_preflight");
        var applied = await git.RunAsync(approval.Destination.Root, preferences, ["update-ref", "--no-deref", "-m", "GitFlow approved integration " + operation.Identifier, approval.Destination.Reference, approval.Commit, approval.Destination.Target], cancellationToken, new(Mutation: true, SensitiveOutput: true));
        TestBoundary?.Invoke("after_target_update");
        var observed = await CheckDestinationAsync(approval.Destination, false, CancellationToken.None);
        if (observed.Target != approval.Commit)
        {
            SaveOperation(attempt, operation with { State = applied.ExitCode == 0 ? "UNKNOWN" : "REJECTED", Detail = "Expected-old update rejected or authoritative target differs; no retry/rollback", Before = approval.Destination.Target, After = observed.Target });
            store.ReviewProjection(attempt, integration: "Target moved / update rejected");
            store.Finish(attempt, applied.ExitCode == 0 ? "BLOCKED" : "AWAITING_REVIEW", "Target moved or destination policy denied CAS. Prepare/validate/approve again; no ordinary push fallback.", operation.Identifier); return;
        }
        SaveOperation(attempt, operation with { State = "CONFIRMED", Before = approval.Destination.Target, After = approval.Commit, Detail = applied.ExitCode == 0 ? "Authoritative exact CAS result confirmed" : "Candidate observed integrated; this CAS was rejected, external authorship unknown" });
        TestBoundary?.Invoke("after_integration_observed");
        store.ReviewProjection(attempt, integration: "Integrated", commit: candidate.Commit, destination: approval.Destination);
        store.Finish(attempt, "SUCCEEDED", "Configured destination contains validated approved candidate; local user checkout untouched. " + (applied.ExitCode == 0 ? "Expected-old update confirmed." : "Observed external effect; authorship unknown."), operation.Identifier);
    }
}
