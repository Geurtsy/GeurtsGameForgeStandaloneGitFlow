// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

public sealed partial class ReviewWorkflow
{
    /// <summary>Adopts only an explicitly repaired clean owned candidate as a new identity, requiring fresh validation and approval.</summary>
    public async Task<IntegrationCandidate> AdoptRepairedCandidateAsync(string oldIdentifier, string confirmedCommit, CancellationToken cancellationToken = default)
    {
        var previous = Record<IntegrationCandidate>("candidates", oldIdentifier, value => value.Identifier);
        if (previous.State is not ("CONFLICT_OR_FAILED" or "REPAIR_REQUIRED")) throw new IOException("Only a retained conflicted/incomplete candidate can use explicit repair adoption.");
        using var gate = journal.Acquire(previous.Plan.Source.Repository); await CheckSourceAsync(previous.Plan.Source, cancellationToken);
        CheckCandidateReservation(previous.Plan);
        await CheckDestinationAsync(previous.Plan.Destination, true, cancellationToken);
        var identity = await operations.IdentityAsync(previous.Plan.Workspace, preferences, cancellationToken);
        var snapshot = await scope.SnapshotAsync(previous.Plan.Workspace, cancellationToken, Path.Combine(previous.Plan.Workspace, ".gitflow_no_source_writes"), []);
        if (snapshot.Head != confirmedCommit || snapshot.Branch != previous.Plan.Branch || snapshot.Changes.Count != 0 || OperationJournal.Canonical(identity.CommonDirectory) != OperationJournal.Canonical(previous.Plan.Source.Repository.CommonDirectory)
            || !await AncestorAsync(previous.Plan.Workspace, previous.Plan.Source.Head, snapshot.Head, cancellationToken) || !await AncestorAsync(previous.Plan.Workspace, previous.Plan.Destination.Target, snapshot.Head, cancellationToken)) throw new IOException("Repaired candidate commit/identity/history or clean state differs from the explicit review.");
        var identifier = Guid.NewGuid().ToString("N"); var plan = previous.Plan with { Identifier = identifier, Summary = "Explicit repair adoption of " + previous.Identifier + "; new C, validation and approval required", CreatedAt = DateTimeOffset.UtcNow };
        var candidate = new IntegrationCandidate(identifier, plan, "PREPARED", snapshot.Head, (await ReadAsync(plan.Workspace, ["rev-parse", snapshot.Head + "^{tree}"], cancellationToken)).Trim(), JsonSerializer.Serialize(snapshot),
            (await operations.TrustAsync(identity, preferences, cancellationToken)).Fingerprint, "Human repaired content adopted; no validation/integration inherited");
        store.AppendReview("candidates", identifier, plan.Source.TaskIdentifier, candidate); return candidate;
    }

    /// <summary>Observes an explicitly owned local bare destination without changing refs or treating remote-tracking state as authoritative.</summary>
    public async Task<IntegrationDestination> InspectDestinationAsync(string directory, string reference, bool exclusiveBareOwnership, CancellationToken cancellationToken = default)
    {
        var root = Path.GetFullPath(directory); RepositoryOperations.RejectLinks(root);
        if (root.StartsWith("\\\\", StringComparison.Ordinal) || new DriveInfo(Path.GetPathRoot(root)!).DriveType != DriveType.Fixed) throw new IOException("Off-host/removable integration route unsupported; no external endpoint or credentials were used.");
        if (!exclusiveBareOwnership) throw new IOException("Confirm this dedicated bare destination is exclusively application-owned; legacy/shared processors are unsupported.");
        if (!Directory.Exists(root) || root.Length > 180 || (await ReadAsync(root, ["rev-parse", "--is-bare-repository"], cancellationToken)).Trim() != "true") throw new IOException("Integration route unsupported: choose an explicitly owned local bare repository; active game checkouts are never updated through raw refs.");
        if (!reference.StartsWith("refs/heads/", StringComparison.Ordinal)) throw new IOException("Use the complete refs/heads/... destination, without wildcards.");
        await ReadAsync(root, ["check-ref-format", reference], cancellationToken);
        var symbolic = await git.RunAsync(root, preferences, ["symbolic-ref", "-q", reference], cancellationToken, new(SensitiveOutput: true));
        if (symbolic.ExitCode != 1) throw new IOException("Symbolic/unknown destination refs are unsupported.");
        var trees = GitClient.ParseWorktrees(await ReadAsync(root, ["worktree", "list", "--porcelain", "-z"], cancellationToken));
        if (trees.Count != 1 || trees.Any(value => value.Branch == reference)) throw new IOException("Destination has linked/checked-out worktrees; raw integration is unavailable.");
        var common = RepositoryPaths.Resolve((await ReadAsync(root, ["rev-parse", "--path-format=absolute", "--git-common-dir"], cancellationToken)).Trim());
        if (OperationJournal.Canonical(common) != OperationJournal.Canonical(root)) throw new IOException("Select the canonical dedicated bare root.");
        var markers = Directory.EnumerateFiles(root, "*.lock", SearchOption.TopDirectoryOnly);
        if (markers.Any() || Directory.Exists(Path.Combine(root, "gameforge_queue"))) throw new IOException("Git/legacy ownership unresolved at the destination; no takeover.");
        var target = (await ReadAsync(root, ["show-ref", "--verify", "--hash", reference], cancellationToken)).Trim();
        await ReadAsync(root, ["cat-file", "-e", target + "^{commit}"], cancellationToken);
        return new("local_bare", root, common, reference, target, await BareTrustAsync(root, cancellationToken), "explicit_exclusive_bare");
    }

    /// <summary>Fingerprints effective bare configuration and hooks; target updates continue honoring the real reference-transaction hook.</summary>
    private async Task<string> BareTrustAsync(string root, CancellationToken cancellationToken)
    {
        var text = new StringBuilder(await ReadAsync(root, ["config", "--null", "--list", "--show-origin"], cancellationToken));
        var setting = await git.RunAsync(root, preferences, ["config", "--path", "--get", "core.hooksPath"], cancellationToken, new(SensitiveOutput: true));
        if (setting.ExitCode is not (0 or 1)) RepositoryOperations.Success(setting);
        var hooks = setting.ExitCode == 0 ? Path.GetFullPath(setting.StandardOutput.Trim(), root) : Path.Combine(root, "hooks");
        RepositoryOperations.RejectLinks(hooks);
        if (Directory.Exists(hooks))
        foreach (var file in Directory.EnumerateFiles(hooks).Where(path => !path.EndsWith(".sample", StringComparison.OrdinalIgnoreCase)).Order())
        {
            RepositoryOperations.RejectLinks(file); if (new FileInfo(file).Length > 1024 * 1024) throw new IOException("Oversized destination hook requires separate review.");
            text.Append(file).Append(CodexAdapter.Hash(await File.ReadAllBytesAsync(file, cancellationToken)));
        }
        return CodexAdapter.Hash(Encoding.UTF8.GetBytes(text.ToString()));
    }

    /// <summary>Previews a clean M2 worktree and non-rewriting merge from exact H/T, including possible merge commit/hooks/signing.</summary>
    public async Task<CandidatePlan> PlanCandidateAsync(string sourceIdentifier, IntegrationDestination destination, string workspace, string strategy, CancellationToken cancellationToken = default)
    {
        var source = Record<ReviewedSource>("sources", sourceIdentifier, value => value.Identifier);
        using var gate = journal.Acquire(source.Repository); await CheckSourceAsync(source, cancellationToken);
        await CheckDestinationAsync(destination, true, cancellationToken);
        await CheckCandidateConfigurationAsync(source.Repository.Root, cancellationToken);
        if (strategy is not ("fast_forward" or "merge")) throw new IOException("Integration strategy unsupported; no rebase or squash fallback.");
        var target = await git.RunAsync(source.Repository.Root, preferences, ["cat-file", "-e", destination.Target + "^{commit}"], cancellationToken, new(SensitiveOutput: true));
        if (target.ExitCode != 0) throw new IOException("Target object is missing locally. Explicitly fetch only the disclosed local target before preparing a candidate.");
        var fastForward = await AncestorAsync(source.Repository.Root, destination.Target, source.Head, cancellationToken);
        if (!fastForward && strategy == "fast_forward") throw new IOException("Integration strategy unsupported for divergent history; explicitly select history-preserving merge.");
        var identifier = Guid.NewGuid().ToString("N"); var branch = "codex/gitflow-candidate-" + identifier;
        var plan = await operations.PlanAsync(source.Repository, preferences, "worktree", [], branch, destination.Target, workspace, "review_" + identifier, cancellationToken);
        var review = "Prepare only the owned candidate; destination remains unchanged.\nH " + source.Head + "\nT " + destination.Target + "\nDestination " + destination.Root + " " + destination.Reference + "\nStrategy " + strategy
            + "\n" + plan.Summary + "\n" + (await operations.TrustAsync(source.Repository, preferences, cancellationToken)).Summary
            + (fastForward ? "\nFast-forward candidate to H." : "\nCreate a local merge commit with exact T/H parents, honoring identity, signing and hooks. Conflicts are retained.");
        var candidatePlan = new CandidatePlan(identifier, source, destination, strategy, Path.GetFullPath(workspace), branch, plan, DiagnosticLog.Redact(review), DateTimeOffset.UtcNow);
        store.AppendReview("candidate_plans", identifier, source.TaskIdentifier, candidatePlan); return candidatePlan;
    }

    /// <summary>Requires a separate disclosed exact local object fetch; no general fetch/pull or implicit asset materialization exists.</summary>
    public async Task FetchTargetAsync(string sourceIdentifier, IntegrationDestination destination, bool confirmedLocalTransfer, CancellationToken cancellationToken = default)
    {
        if (!confirmedLocalTransfer) throw new IOException("Approve the exact local endpoint and target object transfer first.");
        var source = Record<ReviewedSource>("sources", sourceIdentifier, value => value.Identifier);
        using var gate = journal.Acquire(source.Repository); await CheckSourceAsync(source, cancellationToken); await CheckDestinationAsync(destination, true, cancellationToken);
        var id = Guid.NewGuid().ToString("N"); store.AppendReview("target_fetches", id, source.TaskIdentifier, new { state = "INTENT", destination.Root, destination.Target });
        await ReadAsync(source.Repository.Root, ["-c", "protocol.file.allow=always", "fetch", "--no-tags", "--no-write-fetch-head", "--no-auto-maintenance", "--", destination.Root, destination.Target], cancellationToken, true);
        await ReadAsync(source.Repository.Root, ["cat-file", "-e", destination.Target + "^{commit}"], cancellationToken);
        store.AppendReview("target_fetches", id, source.TaskIdentifier, new { state = "OBSERVED", destination.Root, destination.Target });
    }

    /// <summary>Reobserves canonical bare ownership/trust and optionally exact T; stale tips never acquire a fresh implicit base.</summary>
    private async Task<IntegrationDestination> CheckDestinationAsync(IntegrationDestination destination, bool requireTarget, CancellationToken cancellationToken)
    {
        if (destination.Kind != "local_bare") throw new IOException("Integration route unsupported: hosted protection/expected-base guarantees have not been qualified. Use external review; no direct push fallback.");
        var current = await InspectDestinationAsync(destination.Root, destination.Reference, destination.Ownership == "explicit_exclusive_bare", cancellationToken);
        if (current.Root != destination.Root || current.CommonDirectory != destination.CommonDirectory || current.Trust != destination.Trust) throw new IOException("Destination identity, hooks or policy changed; renew review.");
        if (requireTarget && current.Target != destination.Target) throw new IOException("Target moved; prepare, validate and approve a new candidate.");
        return current;
    }

    /// <summary>Prepares exact pinned content within one attempt/lease, preserving conflicts and original worktrees.</summary>
    private async Task PrepareCandidateAsync(QueueAttempt attempt, ReviewOperation operation, OperationJournal.MutationLease gate, CancellationToken cancellationToken)
    {
        var plan = Record<CandidatePlan>("candidate_plans", operation.Subject, value => value.Identifier);
        if (plan.Source.TaskIdentifier != attempt.TaskIdentifier) throw new IOException("Candidate action belongs to another task.");
        await CheckSourceAsync(plan.Source, cancellationToken); await CheckDestinationAsync(plan.Destination, true, cancellationToken);
        store.AppendReview("candidates", plan.Identifier, attempt.TaskIdentifier, new IntegrationCandidate(plan.Identifier, plan, "PREPARATION_INTENT", Attempt: attempt.Identifier), attempt);
        await ReserveCandidateAsync(plan, attempt);
        TestBoundary?.Invoke("before_candidate_worktree");
        await CheckCandidateConfigurationAsync(plan.Source.Repository.Root, cancellationToken);
        var reviewedConfiguration = await ReadAsync(plan.Source.Repository.Root, ["config", "--null", "--list"], cancellationToken);
        var result = await operations.ExecuteWithinGateAsync(plan.WorktreePlan, preferences, plan.WorktreePlan.TrustFingerprint, gate, cancellationToken);
        if (result.State != "SUCCEEDED") throw new IOException("Candidate worktree preparation remains uncertain: " + result.Detail);
        TestBoundary?.Invoke("after_candidate_worktree");
        if ((await ReadAsync(plan.Workspace, ["config", "--null", "--list"], cancellationToken)) != reviewedConfiguration) throw new IOException("New candidate effective configuration differs from reviewed source; workspace retained, no merge dispatched.");
        var canForward = await AncestorAsync(plan.Workspace, plan.Destination.Target, plan.Source.Head, cancellationToken);
        var arguments = canForward ? new[] { "merge", "--ff-only", "--no-edit", plan.Source.Head } : new[] { "merge", "--no-ff", "--no-edit", "-m", "GitFlow reviewed candidate " + plan.Identifier, plan.Source.Head };
        var merge = await git.RunAsync(plan.Workspace, preferences, arguments, cancellationToken, new(Mutation: true, SensitiveOutput: true));
        TestBoundary?.Invoke("after_candidate_merge");
        var identity = await operations.IdentityAsync(plan.Workspace, preferences, cancellationToken);
        var state = await git.InspectAsync(new("candidate", "Candidate", plan.Workspace), preferences, cancellationToken);
        if (merge.ExitCode != 0)
        {
            var detail = "Candidate merge failed; retained files/index. Conflicts: " + string.Join(", ", state.Changes.Where(value => value.IsConflict).Select(value => value.Path));
            store.AppendReview("candidates", plan.Identifier, attempt.TaskIdentifier, new IntegrationCandidate(plan.Identifier, plan, "CONFLICT_OR_FAILED", Detail: detail, Attempt: attempt.Identifier), attempt);
            CompleteReviewStage(attempt, "CONFLICT_RETAINED", detail, "No target update; repair manually or prepare a new candidate"); return;
        }
        await SavePreparedCandidateAsync(attempt, plan, identity, cancellationToken);
    }

    /// <summary>Refuses unqualified worktree-dependent configuration and scripted merge drivers before candidate creation can execute them.</summary>
    private async Task CheckCandidateConfigurationAsync(string root, CancellationToken cancellationToken)
    {
        var configuration = await ReadAsync(root, ["config", "--null", "--list"], cancellationToken);
        var entries = configuration.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        if (entries.Any(entry => entry.StartsWith("includeif.", StringComparison.OrdinalIgnoreCase) || entry.StartsWith("extensions.worktreeconfig\n", StringComparison.OrdinalIgnoreCase)
            || System.Text.RegularExpressions.Regex.IsMatch(entry, @"(?i)^merge\.[^\n]+\.driver\n"))) throw new IOException("Candidate preparation unsupported: conditional/per-worktree configuration or custom merge drivers require separate destination-scope qualification. No setting/helper was disabled.");
        var hooks = await git.RunAsync(root, preferences, ["config", "--path", "--get", "core.hooksPath"], cancellationToken, new(SensitiveOutput: true));
        if (hooks.ExitCode is not (0 or 1)) RepositoryOperations.Success(hooks);
        if (hooks.ExitCode == 0 && !Path.IsPathRooted(hooks.StandardOutput.Trim())) throw new IOException("Candidate preparation requires an explicitly reviewed absolute hook directory; relative hooks may change meaning in a new worktree. Configuration was preserved.");
    }

    /// <summary>Retains candidate ownership through human waits using the same cross-store reservation recognized by M4 agents.</summary>
    private async Task ReserveCandidateAsync(CandidatePlan plan, QueueAttempt attempt)
    {
        var path = CandidateReservationPath(plan);
        if (File.Exists(path)) { CheckCandidateReservation(plan); return; }
        await StateStore.WriteDocumentAsync(path, new AgentWorkspaceReservation(attempt.TaskIdentifier, store.DatabasePath, attempt.Identifier, plan.Workspace));
    }

    /// <summary>Refuses missing/foreign reservations rather than silently adopting an awaiting-review candidate.</summary>
    private void CheckCandidateReservation(CandidatePlan plan)
    {
        var path = CandidateReservationPath(plan);
        if (!File.Exists(path)) throw new IOException("Candidate ownership reservation missing; preserve and reconcile instead of adopting it.");
        var reservation = JsonSerializer.Deserialize<AgentWorkspaceReservation>(File.ReadAllText(path)) ?? throw new IOException("Candidate reservation damaged.");
        if (reservation.TaskIdentifier != plan.Source.TaskIdentifier || !string.Equals(reservation.DatabasePath, store.DatabasePath, StringComparison.OrdinalIgnoreCase)) throw new IOException("Candidate workspace is reserved by another task/store.");
    }

    /// <summary>Uses the canonical physical workspace key shared by existing agent scope checks.</summary>
    private string CandidateReservationPath(CandidatePlan plan) => Path.Combine(journal.CoordinatorDirectory, "agent_workspace_" + OperationJournal.Digest(OperationJournal.Canonical(plan.Workspace)) + ".json");

    /// <summary>Checks exact candidate ancestry/parents/tree and captures its actual clean worktree before permitting validation.</summary>
    private async Task SavePreparedCandidateAsync(QueueAttempt attempt, CandidatePlan plan, RepositoryIdentity identity, CancellationToken cancellationToken)
    {
        var snapshot = await scope.SnapshotAsync(plan.Workspace, cancellationToken, Path.Combine(plan.Workspace, ".gitflow_no_source_writes"), []);
        if (snapshot.Changes.Count != 0 || snapshot.Branch != plan.Branch || !await AncestorAsync(plan.Workspace, plan.Destination.Target, snapshot.Head, cancellationToken) || !await AncestorAsync(plan.Workspace, plan.Source.Head, snapshot.Head, cancellationToken)) throw new IOException("Candidate identity, cleanliness or preserved history differs from the plan.");
        var parents = (await ReadAsync(plan.Workspace, ["rev-list", "--parents", "-n", "1", snapshot.Head], cancellationToken)).Trim().Split(' ');
        if (snapshot.Head != plan.Source.Head && (parents.Length != 3 || parents[1] != plan.Destination.Target || parents[2] != plan.Source.Head)) throw new IOException("Candidate has unexpected merge parents.");
        var tree = (await ReadAsync(plan.Workspace, ["rev-parse", snapshot.Head + "^{tree}"], cancellationToken)).Trim();
        var candidate = new IntegrationCandidate(plan.Identifier, plan, "PREPARED", snapshot.Head, tree, JsonSerializer.Serialize(snapshot), (await operations.TrustAsync(identity, preferences, cancellationToken)).Fingerprint, "History-preserving candidate; validation Not run", attempt.Identifier);
        store.AppendReview("candidates", candidate.Identifier, attempt.TaskIdentifier, candidate, attempt); TestBoundary?.Invoke("candidate_persisted");
        CompleteReviewStage(attempt, "CANDIDATE_PREPARED", "Candidate prepared; validation and integration Not run", candidate.Identifier);
    }
}
