// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Builds reviewed scopes and inspects real bytes/index/refs independently of provider messages.</summary>
public sealed partial class AgentScope(GitClient git, RepositoryOperations operations, OperationJournal journal, ApplicationPreferences preferences, QueueStore store, CodexAdapter adapter)
{
    /// <summary>Updates explicit Git preferences only between attempts; trust fingerprints invalidate prior consent.</summary>
    public void UpdatePreferences(ApplicationPreferences value)
    {
        if (store.Active() is not null) throw new IOException("Execution preferences cannot change during an active attempt.");
        value.Validate(); preferences = value;
    }
    /// <summary>Normalizes physical directories and refuses symlinks, traversal and protected subtrees.</summary>
    internal static string ScopePath(string root, string path)
    {
        var full = Path.GetFullPath(path); RepositoryOperations.RejectLinks(full);
        if (!Contains(root, full)) throw new IOException("Path lies outside the reviewed workspace.");
        return full;
    }

    /// <summary>Compares separator-bound canonical paths instead of unsafe string-prefix matching.</summary>
    internal static bool Contains(string parent, string child) => string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(child)), StringComparison.OrdinalIgnoreCase) || Path.GetFullPath(child).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(parent)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reviews an already prepared, clean task worktree without creating directories or starting a provider turn.</summary>
    public async Task<AgentConsent> ReviewAsync(QueueTask task, string workspace, string taskArea, string[] protectedPaths, CancellationToken cancellationToken = default,
        bool prepareIfMissing = false, bool preserveRetained = false)
    {
        var settings = EffectiveSettings(task);
        var blocker = adapter.ExecutionBlocker(settings);
        if (blocker.Length > 0) throw new IOException(blocker);
        using var gate = journal.Acquire(task.Repository);
        CheckReservation(task, workspace);
        if (!Directory.Exists(workspace))
        {
            if (!prepareIfMissing) throw new IOException("Workspace absent; explicitly select reviewed same-attempt preparation.");
            return await ReviewPreparationAsync(task, workspace, taskArea, protectedPaths, cancellationToken);
        }
        var identity = await operations.IdentityAsync(workspace, preferences, cancellationToken);
        if (OperationJournal.Canonical(identity.CommonDirectory) != OperationJournal.Canonical(task.Repository.CommonDirectory) || OperationJournal.Canonical(identity.Root) == OperationJournal.Canonical(task.Repository.Root)) throw new IOException("Use a separate registered task worktree of this repository; the source checkout is protected.");
        ScopePath(identity.Root, taskArea);
        if (!Directory.Exists(taskArea)) throw new IOException("Select an existing reviewed task directory in the prepared worktree.");
        await operations.EnsureSupportedAsync(identity, preferences, cancellationToken);
        await operations.EnsureQueueHeadlessAsync(identity, preferences, cancellationToken);
        var status = await git.InspectAsync(new(task.Identifier, task.Title, identity.Root), preferences, cancellationToken);
        if (status.Commit is null || status.Branch == "Detached HEAD" || status.Changes.Any(file => file.IsConflict)) throw new IOException("Agent consent requires a named task branch without conflicts; existing work is preserved.");
        if (!status.Branch.StartsWith("codex/", StringComparison.Ordinal)) throw new IOException("Use a codex/ task branch prepared through the reviewed Git workflow.");
        var requestedBase = (await operations.ReadAsync(task.Repository.Root, preferences, ["rev-parse", "--verify", "--end-of-options", task.BaseRevision + "^{commit}"], cancellationToken)).Trim();
        if (status.Commit != requestedBase) throw new IOException("Prepared task worktree does not match the saved task's local base revision; amend/review explicitly.");
        // These paths are enforced by provider permissions once the installed native routes are qualified.
        var paths = protectedPaths.Concat(new[] { task.Repository.Root, identity.CommonDirectory, identity.GitDirectory, Path.Combine(identity.Root, ".git"), Path.Combine(identity.Root, ".codex"), Path.Combine(identity.Root, ".agents"), Path.Combine(identity.Root, ".aws"), Path.GetDirectoryName(store.DatabasePath)!, adapter.ProfileDirectory, journal.CoordinatorDirectory }).Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        foreach (var path in paths) { RepositoryOperations.RejectLinks(path); if (Contains(path, taskArea)) throw new IOException("Writable task area overlaps a protected path."); }
        var instructions = InstructionFiles(identity.Root).ToArray();
        var baseline = await SnapshotAsync(identity.Root, cancellationToken, taskArea, paths);
        var retained = await ReviewedRetainedAsync(task, baseline, preserveRetained, cancellationToken);
        if (status.Changes.Count != 0 && retained is null) throw new IOException("Dirty work requires explicit same-task retained-work review; unrelated edits cannot be adopted.");
        var connection = adapter.Connection!;
        var deniedReads = new[] { Path.GetDirectoryName(store.DatabasePath)!, adapter.ProfileDirectory, journal.CoordinatorDirectory };
        var policy = PermissionConfiguration(identity.Root, taskArea, paths, deniedReads);
        var sourceTrust = await operations.TrustAsync(task.Repository, preferences, cancellationToken);
        var workspaceTrust = await operations.TrustAsync(identity, preferences, cancellationToken);
        return new(Guid.NewGuid().ToString("N"), task.Revision, identity.Root, Path.GetFullPath(taskArea), paths, settings.DefaultModel, settings.DefaultReasoning, connection.AccountReference, connection.ExecutableHash, connection.SchemaHash, CodexAdapter.Hash(Encoding.UTF8.GetBytes(policy)), JsonSerializer.Serialize(baseline), null, instructions, DateTimeOffset.UtcNow, TaskIdentifier: task.Identifier, Repository: task.Repository, BaseCommit: status.Commit, DeniedReadPaths: deniedReads, SourceTrust: sourceTrust.Fingerprint, WorkspaceTrust: workspaceTrust.Fingerprint,
            ContinuationThread: retained?.ThreadIdentifier, RetainedAttempt: retained?.AttemptIdentifier);
    }

    /// <summary>Enumerates instruction references and hashes, rejecting unreviewed executable extension directories.</summary>
    private static IEnumerable<string> InstructionFiles(string workspace)
    {
        foreach (var directory in new[] { ".codex", ".agents" }) if (Directory.Exists(Path.Combine(workspace, directory))) throw new IOException("Task-local skills/configuration require separate qualification; execution refused.");
        for (var current = new DirectoryInfo(workspace); current is not null; current = current.Parent)
            foreach (var name in new[] { "AGENTS.md", "AGENTS.override.md" })
                if (File.Exists(Path.Combine(current.FullName, name))) yield return Path.Combine(current.FullName, name) + "|" + CodexAdapter.Hash(File.ReadAllBytes(Path.Combine(current.FullName, name)));
    }

    /// <summary>Materializes explicit minimal reads, task writes and protected-path exceptions with tool network disabled.</summary>
    internal static string PermissionConfiguration(string workspace, string taskArea, string[] protectedPaths, string[]? deniedReadPaths = null)
    {
        var text = new StringBuilder("# " + CodexAdapter.PolicyVersion + "\n[permissions.gitflow-task.filesystem]\n\":minimal\" = \"read\"\n");
        text.Append(JsonSerializer.Serialize(Path.GetFullPath(workspace))).Append(" = \"read\"\n");
        text.Append(JsonSerializer.Serialize(Path.GetFullPath(taskArea))).Append(" = \"write\"\n");
        foreach (var path in protectedPaths.Order(StringComparer.OrdinalIgnoreCase)) text.Append(JsonSerializer.Serialize(path)).Append(" = ").Append(deniedReadPaths?.Contains(path, StringComparer.OrdinalIgnoreCase) == true ? "\"deny\"\n" : "\"read\"\n");
        text.Append("[permissions.gitflow-task.network]\nenabled = false\n");
        return text.ToString();
    }

    /// <summary>Checks current actual file bytes, including ignored/untracked files, under bounded explicit workspace scope.</summary>
    public async Task<AgentChangeSnapshot> SnapshotAsync(string workspace, CancellationToken cancellationToken = default, string? taskArea = null, IReadOnlyList<string>? protectedPaths = null, IReadOnlyList<string>? excludedOutputs = null)
    {
        var identity = await operations.IdentityAsync(workspace, preferences, cancellationToken);
        var savedScope = store.Tasks().Select(task => task.AgentConsent).LastOrDefault(consent => consent is not null && string.Equals(Path.GetFullPath(consent.Workspace), identity.Root, StringComparison.OrdinalIgnoreCase));
        taskArea ??= savedScope?.TaskArea ?? identity.Root; protectedPaths ??= savedScope?.ProtectedPaths ?? [];
        var status = await git.InspectAsync(new("agent-inspection", "Actual task worktree", identity.Root), preferences, cancellationToken);
        var index = await operations.ReadAsync(identity.Root, preferences, ["ls-files", "--stage", "-z"], cancellationToken);
        var refs = await operations.ReadAsync(identity.Root, preferences, ["for-each-ref", "--format=%(refname) %(objectname)"], cancellationToken);
        var hashes = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase); var metadata = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var changed = status.Changes.Select(file => file.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var stack = new Stack<string>(); stack.Push(identity.Root); long bytes = 0; var entries = 0;
        while (stack.TryPop(out var directory))
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(directory).Order(StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++entries > 100000) throw new IOException("Agent workspace inspection exceeds 100,000 entries; narrow the disposable task worktree.");
                RepositoryOperations.RejectLinks(path);
                if (Path.GetFileName(path) == ".git") continue;
                if (excludedOutputs?.Any(output => Contains(output, path)) == true) continue;
                if (Directory.Exists(path)) { stack.Push(path); continue; }
                var relative = Path.GetRelativePath(identity.Root, path); var information = new FileInfo(path); var length = information.Length;
                // Observe ignored/outside files cheaply, while hashing only approved task content and actual Git changes.
                metadata[relative] = length + ":" + information.LastWriteTimeUtc.Ticks;
                if ((!Contains(taskArea, path) || protectedPaths.Any(protectedPath => Contains(protectedPath, path))) && !changed.Contains(relative)) continue;
                if ((bytes += length) > 256L * 1024 * 1024) throw new IOException("Agent snapshot exceeds 256 MiB; large assets require a separately qualified task scope.");
                hashes[relative] = CodexAdapter.Hash(await File.ReadAllBytesAsync(path, cancellationToken));
            }
        }
        var stable = JsonSerializer.Serialize(new { Repository = identity, status.Commit, status.Branch, Index = index, Refs = refs, Files = hashes, Metadata = metadata, TaskArea = Path.GetFullPath(taskArea) });
        return new(CodexAdapter.Hash(Encoding.UTF8.GetBytes(stable)), status.Commit ?? "", CodexAdapter.Hash(Encoding.UTF8.GetBytes(index)), CodexAdapter.Hash(Encoding.UTF8.GetBytes(refs)), status.Changes, hashes, DateTimeOffset.UtcNow, status.Branch, identity, metadata, Path.GetFullPath(taskArea));
    }

    /// <summary>Rechecks consent and real bytes before dispatch; filesystem observations can never authorize new scope.</summary>
    internal async Task CheckConsentAsync(QueueTask task, CancellationToken cancellationToken)
    {
        var consent = task.AgentConsent ?? throw new IOException("Exact agent consent required.");
        if (consent.MaximumTurnSeconds is < 1 or > 180) throw new IOException("Unsupported turn duration; renew bounded usage consent.");
        if (!consent.UsageConsent || consent.TaskIdentifier != task.Identifier || consent.Repository != task.Repository || consent.TaskRevision != task.Revision) throw new IOException("Missing usage approval or stale task/repository scope consent.");
        CheckReservation(task, consent.Workspace);
        if (consent.Preparation is not null) { await CheckPreparationAsync(task, cancellationToken); return; }
        var identity = await operations.IdentityAsync(consent.Workspace, preferences, cancellationToken);
        if (OperationJournal.Canonical(identity.CommonDirectory) != OperationJournal.Canonical(task.Repository.CommonDirectory)) throw new IOException("Reviewed task worktree repository identity changed.");
        await operations.EnsureSupportedAsync(identity, preferences, cancellationToken);
        await operations.EnsureQueueHeadlessAsync(identity, preferences, cancellationToken);
        if ((await operations.TrustAsync(task.Repository, preferences, cancellationToken)).Fingerprint != consent.SourceTrust || (await operations.TrustAsync(identity, preferences, cancellationToken)).Fingerprint != consent.WorkspaceTrust) throw new IOException("Repository configuration/hooks changed after scope review; renew consent.");
        ScopePath(consent.Workspace, consent.TaskArea);
        var policy = PermissionConfiguration(consent.Workspace, consent.TaskArea, consent.ProtectedPaths, consent.DeniedReadPaths);
        if (CodexAdapter.Hash(Encoding.UTF8.GetBytes(policy)) != consent.PolicyHash || !InstructionFiles(consent.Workspace).SequenceEqual(consent.InstructionSources)) throw new IOException("Policy or effective instructions changed; renew scope review.");
        var baseline = JsonSerializer.Deserialize<AgentChangeSnapshot>(consent.InitialSnapshot)!;
        if ((await SnapshotAsync(consent.Workspace, cancellationToken, consent.TaskArea, consent.ProtectedPaths)).Identity != baseline.Identity) throw new IOException("Reviewed task worktree changed; prior consent is stale.");
    }

    /// <summary>Classifies changed bytes against consent independently of the provider's claimed result.</summary>
    internal static string Violation(AgentConsent consent, AgentChangeSnapshot before, AgentChangeSnapshot after)
    {
        if (before.Repository != after.Repository || before.Branch != after.Branch || before.Head != after.Head || before.IndexIdentity != after.IndexIdentity || before.ReferencesIdentity != after.ReferencesIdentity) return "Protected repository/branch/HEAD/index/refs changed; retain evidence and review manually";
        if (before.Metadata is not null && after.Metadata is not null)
        foreach (var relative in before.Metadata.Keys.Union(after.Metadata.Keys, StringComparer.OrdinalIgnoreCase))
        {
            before.Metadata.TryGetValue(relative, out var previous); after.Metadata.TryGetValue(relative, out var next);
            var path = Path.GetFullPath(relative, consent.Workspace);
            if (previous != next && (!Contains(consent.TaskArea, path) || consent.ProtectedPaths.Any(protectedPath => Contains(protectedPath, path)))) return "Observed filesystem change exceeded reviewed scope: " + relative;
        }
        foreach (var relative in before.ContentHashes.Keys.Union(after.ContentHashes.Keys, StringComparer.OrdinalIgnoreCase))
        {
            before.ContentHashes.TryGetValue(relative, out var previous); after.ContentHashes.TryGetValue(relative, out var next);
            if (previous == next) continue;
            var path = Path.GetFullPath(relative, consent.Workspace);
            if (!Contains(consent.TaskArea, path) || consent.ProtectedPaths.Any(protectedPath => Contains(protectedPath, path))) return "Actual change exceeded reviewed task scope: " + relative;
        }
        return "";
    }

    /// <summary>Checks protected configuration/hook bytes after execution as well as before admission.</summary>
    internal async Task<string> ConfigurationViolationAsync(AgentConsent consent)
    {
        var identity = await operations.IdentityAsync(consent.Workspace, preferences, CancellationToken.None);
        if (consent.Repository is null || (await operations.TrustAsync(consent.Repository, preferences, CancellationToken.None)).Fingerprint != consent.SourceTrust || (await operations.TrustAsync(identity, preferences, CancellationToken.None)).Fingerprint != consent.WorkspaceTrust) return "Protected repository configuration/hooks changed during execution; inspect retained evidence";
        return "";
    }
}
