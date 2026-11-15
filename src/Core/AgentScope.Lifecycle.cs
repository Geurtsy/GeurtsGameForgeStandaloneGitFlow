// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Extends scoped admission with reviewed preparation, retained work and durable cross-store workspace reservations.</summary>
public sealed partial class AgentScope
{
    /// <summary>Resolves an explicit task override once; changing defaults never substitutes the model already approved in consent.</summary>
    internal CodexSettings EffectiveSettings(QueueTask task)
    {
        var settings = store.ReadCodexSettings();
        return settings with { DefaultModel = task.ModelOverride.Length > 0 ? task.ModelOverride : settings.DefaultModel, DefaultReasoning = task.ReasoningOverride.Length > 0 ? task.ReasoningOverride : settings.DefaultReasoning };
    }

    /// <summary>Finds only the same task's last stopped, inspected terminal attempt; external or ambiguous edits cannot be silently adopted.</summary>
    private async Task<AgentRun?> ReviewedRetainedAsync(QueueTask task, AgentChangeSnapshot current, bool approved, CancellationToken cancellationToken)
    {
        if (!approved) return null;
        var previous = store.Attempts(task.Identifier).LastOrDefault(attempt => store.AgentRun(attempt.Identifier) is not null) ?? throw new IOException("No same-task attempt owns this retained work.");
        var run = store.AgentRun(previous.Identifier) ?? throw new IOException("No provider result owns this retained work.");
        if (run.ProviderOutcome is not ("completed" or "failed" or "interrupted") || run.ResultSnapshot.Length == 0 || store.Active() is not null || store.Processes(previous.Identifier).Any(process => !OwnedChildProcess.IsStopped(process))) throw new IOException("Prior provider outcome or process ownership is unresolved; retained work cannot be reused.");
        var saved = JsonSerializer.Deserialize<AgentChangeSnapshot>(run.ResultSnapshot)!;
        if (saved.Identity != current.Identity)
        {
            var reviewed = store.ReviewRecords<ReviewedSource>("sources", task.Identifier).LastOrDefault(value => value.AgentAttempt == previous.Identifier && value.Revision == previous.Snapshot.Revision && value.Revision < task.Revision);
            if (reviewed is not null)
            {
                var committed = JsonSerializer.Deserialize<AgentChangeSnapshot>(reviewed.Snapshot)!;
                if (ReviewWorkflow.SameWorkspace(committed, current) && committed.Head == task.BaseRevision) saved = current;
            }
        }
        var old = previous.Snapshot.AgentConsent!;
        if (run.PreparedTrust.Length > 0) old = old with { WorkspaceTrust = run.PreparedTrust };
        if (saved.Identity != current.Identity || old.Repository != task.Repository || OperationJournal.Canonical(old.Workspace) != OperationJournal.Canonical(current.Repository!.Root)) throw new IOException("Retained result is stale or belongs to another workspace. Inspect external edits; no automatic adoption.");
        var violation = await ConfigurationViolationAsync(old);
        if (violation.Length > 0) throw new IOException(violation);
        cancellationToken.ThrowIfCancellationRequested();
        return old.AccountReference == adapter.Connection?.AccountReference ? run : run with { ThreadIdentifier = null, TurnIdentifier = null };
    }

    /// <summary>Reviews an absent destination against the existing M2 plan without creating a workspace or nesting a queue task.</summary>
    private async Task<AgentConsent> ReviewPreparationAsync(QueueTask task, string workspace, string taskArea, string[] protectedPaths, CancellationToken cancellationToken)
    {
        ScopePath(workspace, taskArea);
        if (!task.Target.StartsWith("codex/", StringComparison.Ordinal)) throw new IOException("Same-attempt preparation requires an explicit codex/ branch.");
        await operations.EnsureQueueHeadlessAsync(task.Repository, preferences, cancellationToken);
        var plan = await operations.PlanAsync(task.Repository, preferences, "worktree", [], task.Target, task.BaseRevision, workspace, task.Identifier, cancellationToken);
        var relativeArea = Path.GetRelativePath(workspace, taskArea).Replace('\\', '/');
        if (relativeArea != ".")
        {
            var type = (await operations.ReadAsync(task.Repository.Root, preferences, ["cat-file", "-t", plan.BaseCommit + ":" + relativeArea], cancellationToken)).Trim();
            if (type != "tree") throw new IOException("Select a directory present in the approved base; task directory creation is not implicit preparation.");
        }
        var instructions = await PlannedInstructionsAsync(plan, cancellationToken);
        var settings = EffectiveSettings(task); var connection = adapter.Connection!;
        var paths = protectedPaths.Concat(new[] { task.Repository.Root, task.Repository.CommonDirectory, Path.Combine(workspace, ".git"), Path.Combine(workspace, ".codex"), Path.Combine(workspace, ".agents"), Path.Combine(workspace, ".aws"), Path.GetDirectoryName(store.DatabasePath)!, adapter.ProfileDirectory, journal.CoordinatorDirectory }).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var path in paths) { RepositoryOperations.RejectLinks(path); if (Contains(path, taskArea)) throw new IOException("Writable task area overlaps a protected path."); }
        var denied = new[] { Path.GetDirectoryName(store.DatabasePath)!, adapter.ProfileDirectory, journal.CoordinatorDirectory };
        var pending = new AgentChangeSnapshot("PENDING_APPROVED_PREPARATION", plan.BaseCommit, "pending", "pending", [], new Dictionary<string, string>(), DateTimeOffset.UtcNow, task.Target);
        return new(Guid.NewGuid().ToString("N"), task.Revision, Path.GetFullPath(workspace), Path.GetFullPath(taskArea), paths, settings.DefaultModel, settings.DefaultReasoning,
            connection.AccountReference, connection.ExecutableHash, connection.SchemaHash, CodexAdapter.Hash(Encoding.UTF8.GetBytes(PermissionConfiguration(workspace, taskArea, paths, denied))),
            JsonSerializer.Serialize(pending), plan, instructions, DateTimeOffset.UtcNow, TaskIdentifier: task.Identifier, Repository: task.Repository, BaseCommit: plan.BaseCommit, DeniedReadPaths: denied, SourceTrust: plan.TrustFingerprint);
    }

    /// <summary>Freezes committed instruction identities and refuses executable project extension roots before preparation writes.</summary>
    private async Task<string[]> PlannedInstructionsAsync(GitOperationPlan plan, CancellationToken cancellationToken)
    {
        var tree = await operations.ReadAsync(plan.Repository.Root, preferences, ["ls-tree", "-r", "-z", plan.BaseCommit], cancellationToken);
        var references = new List<string>();
        foreach (var entry in tree.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = entry.IndexOf('\t'); if (separator < 0) throw new IOException("Invalid planned tree manifest.");
            var path = entry[(separator + 1)..];
            if (path.StartsWith(".codex/", StringComparison.OrdinalIgnoreCase) || path.StartsWith(".agents/", StringComparison.OrdinalIgnoreCase) || path is ".mcp.json" or "hooks.json") throw new IOException("Planned worktree contains executable extensions/configuration requiring separate review.");
            if (Path.GetFileName(path) is "AGENTS.md" or "AGENTS.override.md") references.Add("git:" + plan.BaseCommit + ":" + path + "|" + entry[..separator].Split(' ')[2]);
        }
        foreach (var reference in InstructionFiles(Path.GetDirectoryName(plan.Destination)!)) references.Add(reference);
        return references.ToArray();
    }

    /// <summary>Rechecks the exact approved worktree plan and instructions before claiming or executing preparation.</summary>
    private async Task CheckPreparationAsync(QueueTask task, CancellationToken cancellationToken)
    {
        var consent = task.AgentConsent!; var plan = consent.Preparation!;
        if (plan.Repository != task.Repository || plan.Kind != "worktree" || plan.Label != task.Identifier || plan.Destination != consent.Workspace || plan.BaseCommit != consent.BaseCommit || Directory.Exists(plan.Destination) || File.Exists(plan.Destination)) throw new IOException("Preparation identity/destination changed; review existing work instead of recreating it.");
        var current = await operations.PlanAsync(task.Repository, preferences, "worktree", [], plan.Argument, plan.BaseCommit, plan.Destination, plan.Label, cancellationToken);
        if (current.StateFingerprint != plan.StateFingerprint || current.TrustFingerprint != plan.TrustFingerprint || !(await PlannedInstructionsAsync(plan, cancellationToken)).SequenceEqual(consent.InstructionSources)) throw new IOException("Preparation source/base/configuration/instructions changed after review.");
        if (CodexAdapter.Hash(Encoding.UTF8.GetBytes(PermissionConfiguration(consent.Workspace, consent.TaskArea, consent.ProtectedPaths, consent.DeniedReadPaths))) != consent.PolicyHash) throw new IOException("Preparation policy changed.");
    }

    /// <summary>Runs approved preparation inside the existing ownership lease and captures its clean real baseline before any turn.</summary>
    internal async Task<(AgentChangeSnapshot Snapshot, string Trust)> PrepareAsync(QueueAttempt attempt, OperationJournal.MutationLease lease, CancellationToken cancellationToken)
    {
        var consent = attempt.Snapshot.AgentConsent!; var plan = consent.Preparation!;
        var result = await operations.ExecuteWithinGateAsync(plan, attempt.Preferences ?? preferences, plan.TrustFingerprint, lease, cancellationToken);
        if (result.State != "SUCCEEDED") throw new IOException("Workspace preparation did not complete: " + result.Detail);
        var snapshot = await SnapshotAsync(consent.Workspace, cancellationToken, consent.TaskArea, consent.ProtectedPaths);
        if (snapshot.Head != plan.BaseCommit || snapshot.Branch != plan.Argument || snapshot.Changes.Count != 0 || snapshot.Repository is null || OperationJournal.Canonical(snapshot.Repository.CommonDirectory) != OperationJournal.Canonical(plan.Repository.CommonDirectory)) throw new IOException("Prepared workspace identity/base/clean state could not be verified.");
        if (!Directory.Exists(consent.TaskArea)) throw new IOException("Approved task directory was not materialized; no turn was sent.");
        var trust = await operations.TrustAsync(snapshot.Repository, preferences, cancellationToken);
        return (snapshot, trust.Fingerprint);
    }

    /// <summary>Recognizes an interrupted same-attempt M2 preparation from its journal and actual workspace; never recreates it.</summary>
    internal async Task<AgentRun> RecoverPreparationAsync(QueueAttempt attempt, AgentRun run, OperationJournal.MutationLease lease, CancellationToken cancellationToken)
    {
        var plan = attempt.Snapshot.AgentConsent!.Preparation!;
        var records = await operations.ReconcileWithinGateAsync(plan.Repository, attempt.Preferences ?? preferences, lease, cancellationToken);
        var operation = records.SingleOrDefault(record => record.Plan.Identifier == plan.Identifier);
        if (operation is null || operation.State == "FAILED_NO_CHANGE") return run;
        if (operation.State != "SUCCEEDED") throw new IOException("Preparation outcome remains uncertain; retained M2 journal requires review, no replay.");
        var snapshot = await SnapshotAsync(plan.Destination, cancellationToken, attempt.Snapshot.AgentConsent.TaskArea, attempt.Snapshot.AgentConsent.ProtectedPaths);
        if (snapshot.Head != plan.BaseCommit || snapshot.Branch != plan.Argument || snapshot.Changes.Count != 0 || snapshot.Repository is null) throw new IOException("Prepared workspace changed before a baseline was durably captured; preserve and inspect.");
        var trust = await operations.TrustAsync(snapshot.Repository, preferences, cancellationToken);
        return run with { PreparedSnapshot = JsonSerializer.Serialize(snapshot), PreparedTrust = trust.Fingerprint, Phase = "RECOVERED_PREPARATION", ProviderOutcome = "notStarted" };
    }

    /// <summary>Prevents automatic reuse of an awaiting-review workspace, including from another data directory.</summary>
    internal void CheckReservation(QueueTask task, string workspace)
    {
        var path = ReservationPath(workspace);
        if (!File.Exists(path)) return;
        var reservation = JsonSerializer.Deserialize<AgentWorkspaceReservation>(File.ReadAllText(path)) ?? throw new IOException("Damaged agent workspace reservation; preserve it.");
        if (reservation.TaskIdentifier != task.Identifier || !string.Equals(reservation.DatabasePath, store.DatabasePath, StringComparison.OrdinalIgnoreCase)) throw new IOException("Workspace remains reserved for another task/store, including awaiting-review work. No automatic adoption.");
    }

    /// <summary>Persists workspace ownership under the held shared mutation gate before starting provider work.</summary>
    internal Task ReserveAsync(QueueAttempt attempt)
    {
        CheckReservation(attempt.Snapshot, attempt.Snapshot.AgentConsent!.Workspace);
        return StateStore.WriteDocumentAsync(ReservationPath(attempt.Snapshot.AgentConsent.Workspace), new AgentWorkspaceReservation(attempt.TaskIdentifier, store.DatabasePath, attempt.Identifier, attempt.Snapshot.AgentConsent.Workspace));
    }

    /// <summary>Maps physical workspace aliases to one coordinator-owned reservation record.</summary>
    private string ReservationPath(string workspace) => Path.Combine(journal.CoordinatorDirectory, "agent_workspace_" + OperationJournal.Digest(OperationJournal.Canonical(workspace)) + ".json");
}

/// <summary>Retains task ownership after the global execution slot is released, without granting execution consent.</summary>
internal sealed record AgentWorkspaceReservation(string TaskIdentifier, string DatabasePath, string AttemptIdentifier, string Workspace);
