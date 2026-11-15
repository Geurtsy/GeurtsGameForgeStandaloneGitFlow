// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Coordinates local desktop writers across data directories and retains durable per-operation evidence.</summary>
public sealed class OperationJournal(string? coordinatorDirectory = null)
{
    private readonly string _root = coordinatorDirectory ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeurtsGameForge", "GitFlowOperations");
    public string CoordinatorDirectory => _root;
    public static readonly AsyncLocal<string?> QueueScope = new();
    private readonly object _processEvidenceGate = new();

    /// <summary>Acquires the one per-user local runner gate across alternate stores without waiting on a database transaction.</summary>
    public IDisposable AcquireRunner()
    {
        Directory.CreateDirectory(_root);
        try { return new FileStream(Path.Combine(_root, "runner.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new IOException("Another local GitFlow runner owns dispatch; heartbeat age does not authorise takeover."); }
    }

    /// <summary>Retains a global recovery marker across stores and process crashes before external dispatch.</summary>
    public Task PendingAsync(QueueBarrier barrier) => StateStore.WriteDocumentAsync(Path.Combine(_root, "queue_barrier.json"), barrier);

    /// <summary>Reads a recovery barrier without creating state or taking legacy ownership.</summary>
    public QueueBarrier? Pending() => File.Exists(Path.Combine(_root, "queue_barrier.json"))
        ? JsonSerializer.Deserialize<QueueBarrier>(File.ReadAllText(Path.Combine(_root, "queue_barrier.json"))) ?? throw new InvalidDataException("Damaged recovery barrier; preserve it.") : null;

    /// <summary>Clears only a fully persisted matching attempt barrier, never a Git lock or workspace.</summary>
    public void ClearPending(string attempt)
    {
        if (Pending()?.AttemptIdentifier != attempt) throw new IOException("Recovery marker changed; conflicting dispatch blocked.");
        File.Delete(Path.Combine(_root, "queue_barrier.json"));
    }

    /// <summary>Acquires a common-repository lock without touching Git locks or existing queue ownership.</summary>
    public IDisposable Acquire(RepositoryIdentity repository)
    {
        Directory.CreateDirectory(_root);
        FileStream global;
        try { global = new FileStream(Path.Combine(_root, "mutation.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new IOException("Repository busy: another application-issued mutation is active."); }
        try
        {
        var manualPath = Path.Combine(_root, "manual_process.json");
        if (File.Exists(manualPath))
        {
            var manual = JsonSerializer.Deserialize<ManualProcessBarrier>(File.ReadAllText(manualPath)) ?? throw new InvalidDataException("Damaged manual process evidence; preserve the global barrier.");
            if (!(manual.Processes ?? [manual.Process]).All(OwnedChildProcess.IsStopped)) throw new IOException("Repository busy: an owned manual process/descendant still exists; retain global mutation capacity.");
            // Only process capacity is released. Per-repository intent/review evidence still blocks replay.
            File.Delete(manualPath);
        }
        if (Pending() is { } barrier && barrier.AttemptIdentifier != QueueScope.Value)
            throw new IOException("Unknown outcome or active queue operation: reconcile the owning store before another mutation. " + barrier.DatabasePath);
        var folder = Folder(repository);
        Directory.CreateDirectory(folder);
        try { return new MutationGate(global, new FileStream(Path.Combine(folder, "writer.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)); }
        catch (IOException) { throw new IOException("Another GitFlow instance owns a write for this shared repository. Keep read-only inspection; retry only after review."); }
        }
        catch { global.Dispose(); throw; }
    }

    /// <summary>Issues an explicit lease so the approved worktree service and agent can share one already-held mutation gate.</summary>
    internal MutationLease AcquireLease(RepositoryIdentity repository) => new(this, Canonical(repository.CommonDirectory), Acquire(repository));

    /// <summary>Represents existing ownership, not ambient reentrancy; only the issuing coordinator can validate it.</summary>
    internal sealed class MutationLease(OperationJournal owner, string commonDirectory, IDisposable handles) : IDisposable
    {
        private bool _disposed;
        /// <summary>Rejects expired leases and attempts to borrow a gate for another repository or coordinator.</summary>
        internal void Validate(OperationJournal coordinator, RepositoryIdentity repository)
        { if (_disposed || !ReferenceEquals(owner, coordinator) || commonDirectory != Canonical(repository.CommonDirectory)) throw new IOException("Invalid or expired shared mutation lease."); }
        /// <summary>Releases the underlying OS gates once after all stages have finished.</summary>
        public void Dispose() { if (_disposed) return; _disposed = true; handles.Dispose(); }
    }

    /// <summary>Acquires the secondary shared-cache gate after the caller already holds the global/repository mutation gate.</summary>
    internal IDisposable AcquireCache(string mediaDirectory)
    {
        var folder = Folder(new RepositoryIdentity(mediaDirectory, mediaDirectory, mediaDirectory));
        Directory.CreateDirectory(folder);
        try { return new FileStream(Path.Combine(folder, "writer.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new IOException("Shared LFS cache is busy; no second transfer was started."); }
    }

    /// <summary>Persists manual process ownership before resume, sharing queue evidence when a native attempt already owns it.</summary>
    internal IDisposable ObserveOwnedProcesses(GitOperationPlan plan)
    {
        var previous = OwnedChildProcess.BeforeResume.Value;
        OwnedChildProcess.BeforeResume.Value = evidence =>
        {
            if (QueueScope.Value is null)
            {
                lock (_processEvidenceGate)
                {
                Directory.CreateDirectory(_root);
                var path = Path.Combine(_root, "manual_process.json"); var temporary = path + ".tmp_" + Guid.NewGuid().ToString("N");
                var previousRecord = File.Exists(path) ? JsonSerializer.Deserialize<ManualProcessBarrier>(File.ReadAllText(path)) ?? throw new InvalidDataException("Damaged manual process evidence.") : null;
                if (previousRecord is not null && previousRecord.OperationIdentifier != plan.Identifier) throw new IOException("Manual process evidence changed; preserve the barrier.");
                var active = (previousRecord?.Processes ?? (previousRecord is null ? [] : new[] { previousRecord.Process })).Where(process => !OwnedChildProcess.IsStopped(process)).Append(evidence).DistinctBy(process => process.JobName).ToArray();
                if (active.Length > 128) throw new IOException("Owned manual readers exceed the bounded process evidence limit.");
                var bytes = JsonSerializer.SerializeToUtf8Bytes(new ManualProcessBarrier(plan.Identifier, plan.Repository, evidence, active));
                // The child is suspended here. A failed flush/promotion prevents it from running at all.
                using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None)) { output.Write(bytes); output.Flush(true); }
                File.Move(temporary, path, true);
                }
            }
            previous?.Invoke(evidence);
        };
        return new ProcessObservation(previous);
    }

    /// <summary>Reads retained intents and failures; unknown records block mutations instead of being discarded.</summary>
    public IReadOnlyList<OperationRecord> Read(RepositoryIdentity repository)
    {
        var folder = Folder(repository);
        if (!Directory.Exists(folder)) return [];
        return Directory.GetFiles(folder, "operation_*.json").Select(path =>
        {
            var record = JsonSerializer.Deserialize<OperationRecord>(File.ReadAllText(path))
                ?? throw new InvalidDataException("An operation record is damaged; preserve it for review.");
            if (record.SchemaVersion != 1) throw new InvalidDataException("Unsupported operation journal version.");
            if (record.State is not ("INTENT" or "REVIEW_REQUIRED" or "SUCCEEDED" or "FAILED_NO_CHANGE" or "REVIEWED"))
                throw new InvalidDataException("Unknown operation state; preserve the journal and keep mutations blocked.");
            if (Canonical(record.Plan.Repository.CommonDirectory) != Canonical(repository.CommonDirectory))
                throw new InvalidDataException("Operation record belongs to a different shared repository.");
            return record;
        }).ToArray();
    }

    /// <summary>Durably records intent before dispatch and outcome only after actual Git inspection.</summary>
    public Task SaveAsync(OperationRecord record)
    {
        var plan = record.Plan;
        if (plan.Kind == "commit")
            plan = plan with { Argument = "[Commit message omitted from durable operation evidence]",
                Summary = plan.Summary.Split("\nMessage: ", 2)[0] + "\nCommit message remains caller-owned." };
        return StateStore.WriteDocumentAsync(
            Path.Combine(Folder(plan.Repository), "operation_" + Guid.ParseExact(plan.Identifier, "N").ToString("N") + ".json"),
            record with { Plan = plan, Detail = DiagnosticLog.Redact(record.Detail), UpdatedAt = DateTimeOffset.UtcNow });
    }

    /// <summary>Persists a verified workspace association without inventing task or queue state.</summary>
    public Task SaveWorkspaceAsync(WorkspaceRecord record) => StateStore.WriteDocumentAsync(
        Path.Combine(Folder(record.Repository), "workspace_" + Digest(Canonical(record.Path)) + ".json"), record);

    /// <summary>Allocates an owned progress location only for an explicitly approved transfer.</summary>
    public string ProgressPath(GitOperationPlan plan) => Path.Combine(Folder(plan.Repository), "transfer_" + Guid.ParseExact(plan.Identifier, "N").ToString("N") + ".progress");

    /// <summary>Maps equivalent Windows repository paths to the same desktop coordination directory.</summary>
    private string Folder(RepositoryIdentity repository) => Path.Combine(_root, Digest(Canonical(repository.CommonDirectory)));

    /// <summary>Canonicalizes local identities without treating a worktree as a separate repository lock.</summary>
    internal static string Canonical(string path) => OperatingSystem.IsWindows() ? RepositoryPaths.Resolve(path).ToUpperInvariant() : Path.GetFullPath(path).TrimEnd('/');

    /// <summary>Fingerprints bounded preconditions and identities without retaining their sensitive raw values.</summary>
    internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    /// <summary>Releases repository and global handles in reverse acquisition order.</summary>
    private sealed class MutationGate(IDisposable global, IDisposable repository) : IDisposable
    {
        /// <summary>Releases only owned operating-system handles; persistent evidence is preserved separately.</summary>
        public void Dispose() { repository.Dispose(); global.Dispose(); }
    }

    /// <summary>Restores the caller's process observer after one complete manual operation and its reconciliation reads.</summary>
    private sealed class ProcessObservation(Action<OwnedProcessEvidence>? previous) : IDisposable
    {
        /// <summary>Restores only the async execution context; persisted process evidence remains for kernel verification.</summary>
        public void Dispose() => OwnedChildProcess.BeforeResume.Value = previous;
    }
}

/// <summary>Links a shared local recovery barrier to its authoritative native store and attempt.</summary>
public sealed record QueueBarrier(string DatabasePath, string AttemptIdentifier, string Owner, long Generation);

/// <summary>Retains the last manual command's job until kernel evidence proves global mutation capacity can be released.</summary>
public sealed record ManualProcessBarrier(string OperationIdentifier, RepositoryIdentity Repository, OwnedProcessEvidence Process, OwnedProcessEvidence[]? Processes = null);
