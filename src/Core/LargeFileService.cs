// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Describes a real pointer and its selected local verification/materialisation state.</summary>
public sealed record LargeFileEntry(string Path, string ObjectIdentifier, long Size, string Status, bool Eligible, string CachePath);

/// <summary>Binds an LFS review to exact files, revision, endpoint, storage and working/index state.</summary>
public sealed record LargeFilePlan(GitOperationPlan Operation, string Remote, string Endpoint, string MediaDirectory,
    LargeFileEntry[] Entries, string IncludeFilter, string Summary);

/// <summary>Uses installed Git LFS for scoped transfers and cached checkout without replacing its protocol or cache.</summary>
public sealed class LargeFileService(GitClient git, RepositoryOperations operations, DiagnosticLog diagnostics, OperationJournal journal)
{
    private readonly ConcurrentDictionary<string, (long Length, long Written, long Created, string Identifier)> _verified = new(StringComparer.OrdinalIgnoreCase);
    public int IntegrityChecks { get; private set; }

    /// <summary>Lists current-revision LFS pointers without scanning or hashing the large-object cache.</summary>
    public async Task<IReadOnlyList<LargeFileEntry>> InspectAsync(RepositoryIdentity repository, ApplicationPreferences preferences, CancellationToken cancellationToken)
    {
        await operations.ReadAsync(repository.Root, preferences, ["lfs", "version"], cancellationToken);
        var json = await operations.ReadAsync(repository.Root, preferences, ["lfs", "ls-files", "--json", "HEAD"], cancellationToken, true);
        using var document = JsonDocument.Parse(json);
        return document.RootElement.GetProperty("files").EnumerateArray().Select(file => new LargeFileEntry(
            file.GetProperty("name").GetString()!, file.GetProperty("oid").GetString()!, file.GetProperty("size").GetInt64(),
            file.GetProperty("checkout").GetBoolean() ? "Content present (not integrity-verified by this inspection)" : "Pointer / content absent", false, "")).ToArray();
    }

    /// <summary>Resolves only explicit selected paths and verifies their actual effective local cache objects once.</summary>
    public async Task<LargeFilePlan> PlanAsync(RepositoryIdentity repository, ApplicationPreferences preferences, string[] paths, string remote, CancellationToken cancellationToken)
    {
        await operations.EnsureSupportedAsync(repository, preferences, cancellationToken);
        if (paths.Length == 0) throw new InvalidOperationException("Select individual LFS files first.");
        var remotes = (await operations.ReadAsync(repository.Root, preferences, ["remote"], cancellationToken)).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        if (string.IsNullOrWhiteSpace(remote))
        {
            if (remotes.Length > 1) throw new InvalidOperationException("Choose an existing remote explicitly; there is no unique remote.");
            remote = remotes.FirstOrDefault() ?? "";
        }
        if (remote.Length != 0 && !remotes.Contains(remote)) throw new InvalidOperationException("Select a locally configured remote name. No remote was assumed.");
        var branch = (await operations.OptionalAsync(repository.Root, preferences, ["symbolic-ref", "--short", "HEAD"], cancellationToken))?.Trim()
            ?? throw new InvalidOperationException("Select a local branch before large-file materialisation.");
        if (!Regex.IsMatch(branch, @"^[A-Za-z0-9_./-]+$")) throw new InvalidOperationException("This branch name cannot be safely expressed in the installed LFS scoped-remote adapter.");
        var head = (await operations.ReadAsync(repository.Root, preferences, ["rev-parse", "--verify", "HEAD"], cancellationToken)).Trim();
        var prefix = remote.Length == 0 ? [] : Prefix(branch, remote);
        var environment = await operations.ReadAsync(repository.Root, preferences, [.. prefix, "lfs", "env"], cancellationToken, true);
        var media = EnvironmentValue(environment, "LocalMediaDir");
        var endpointLine = remote.Length == 0 ? "" : environment.Split('\n').FirstOrDefault(line => line.StartsWith("Endpoint (" + remote + ")=", StringComparison.Ordinal))?.Split('=', 2)[1].TrimEnd('\r')
            ?? EnvironmentValue(environment, "Endpoint");
        var endpoint = Regex.Replace(endpointLine, @" \(auth=.*\)$", "");
        if (remote.Length != 0 && (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.UserInfo) || !string.IsNullOrEmpty(uri.Query) ||
            uri.Scheme is not ("https" or "http" or "file"))) throw new InvalidOperationException("LFS endpoint is unavailable or contains embedded credentials/unsupported transport. Keep authentication in the tool's credential flow.");
        if (Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) && endpointUri.Scheme == "http" && !endpointUri.IsLoopback) throw new InvalidOperationException("Unencrypted non-loopback LFS endpoints are unsupported.");
        RepositoryOperations.RejectLinks(media);
        var all = await InspectAsync(repository, preferences, cancellationToken);
        var index = await operations.IndexAsync(repository, preferences, cancellationToken);
        var entries = new List<LargeFileEntry>();
        foreach (var path in paths.Distinct(StringComparer.Ordinal))
        {
            var full = RepositoryOperations.LiteralPath(repository, path);
            if (path.IndexOfAny(['*', '?', '[', ']', ',', '!', '#', '\\', '\r', '\n']) >= 0)
                throw new InvalidOperationException("This literal filename cannot be expressed as an exact installed LFS pattern. No scope was broadened: " + path);
            var pointer = all.SingleOrDefault(value => value.Path == path) ?? throw new InvalidOperationException("Selection is not a current-revision LFS pointer: " + path);
            if (!Regex.IsMatch(pointer.ObjectIdentifier, "^[0-9a-f]{64}$")) throw new InvalidDataException("Unsupported LFS object identifier.");
            var headIndex = await operations.ReadAsync(repository.Root, preferences, ["--literal-pathspecs", "ls-tree", "-r", "-z", head, "--", path], cancellationToken, true);
            var headObject = headIndex.Split(' ', '\t')[2];
            var indexEntry = index.Split('\0', StringSplitOptions.RemoveEmptyEntries).SingleOrDefault(line => line[(line.IndexOf('\t') + 1)..] == path);
            var stagedAlternative = indexEntry is null || !indexEntry.Contains(" " + headObject + " 0\t", StringComparison.Ordinal);
            var cachePath = Path.Combine(media, pointer.ObjectIdentifier[..2], pointer.ObjectIdentifier[2..4], pointer.ObjectIdentifier);
            if (cachePath.Length > 259) throw new InvalidOperationException($"Configured LFS cache path exceeds 259 characters ({cachePath.Length}): {cachePath}. The shared cache was not relocated.");
            var status = await VerifyObjectAsync(cachePath, pointer.ObjectIdentifier, pointer.Size, cancellationToken);
            var eligible = false;
            if (stagedAlternative) status = "STAGED_ALTERNATIVE — index differs from the pinned revision";
            else if (!File.Exists(full)) status = "MISSING_WORKING_FILE — deletion is preserved";
            else
            {
                var working = new FileInfo(full);
                if (working.Length <= 1024 && await IsPointerAsync(full, pointer.ObjectIdentifier, pointer.Size, cancellationToken)) eligible = true;
                else if (working.Length == pointer.Size && await RepositoryOperations.FileFingerprintAsync(full, cancellationToken) == pointer.ObjectIdentifier.ToUpperInvariant()) status = "MATERIALISED";
                else status = "MODIFIED — working content is preserved";
            }
            entries.Add(pointer with { Status = status, Eligible = eligible, CachePath = cachePath });
        }
        var eligibleEntries = entries.Where(entry => entry.Eligible).ToArray();
        var include = string.Join(',', eligibleEntries.Select(entry => "/" + entry.Path));
        if (eligibleEntries.Length != 0)
        {
            // Ask the installed matcher for its actual expansion before approving any transfer or checkout.
            var expandedJson = await operations.ReadAsync(repository.Root, preferences,
                ["lfs", "ls-files", "--json", "--include=" + include, "--exclude=", head], cancellationToken, true);
            using var expanded = JsonDocument.Parse(expandedJson);
            var actualPaths = expanded.RootElement.GetProperty("files").EnumerateArray().Select(value => value.GetProperty("name").GetString()!).Order(StringComparer.Ordinal);
            if (!actualPaths.SequenceEqual(eligibleEntries.Select(value => value.Path).Order(StringComparer.Ordinal)))
                throw new InvalidOperationException("Installed LFS pattern expansion is not the exact approved path set. No download or checkout was started.");
        }
        var trust = await operations.TrustAsync(repository, preferences, cancellationToken);
        var summary = $"Pinned revision: {head}\nWorktree: {repository.Root}\nEffective media directory: {media}\nRemote: {remote}\nEndpoint: {endpoint}\n" +
            string.Join('\n', entries.Select(value => $"{value.Path} | {value.ObjectIdentifier} | {value.Size} logical bytes | {value.Status}")) +
            $"\nMissing distinct objects: {eligibleEntries.Where(value => value.Status == "MISSING").Select(value => value.ObjectIdentifier).Distinct().Count()}" +
            $"\nKnown missing logical bytes: {eligibleEntries.Where(value => value.Status == "MISSING").DistinctBy(value => value.ObjectIdentifier).Sum(value => value.Size)}; wire transfer size unknown.\n" +
            "Cached-only never invokes fetch. Download approval covers only the displayed missing objects and endpoint. No history fetch, cache relocation, deletion or pruning.";
        var operation = new GitOperationPlan(Guid.NewGuid().ToString("N"), "lfs", repository, branch, head, index,
            await operations.FingerprintAsync(repository, preferences, paths, cancellationToken), trust.Fingerprint,
            paths, "", head, media, remote, DiagnosticLog.Redact(summary));
        return new LargeFilePlan(operation, remote, endpoint, media, entries.ToArray(), include, DiagnosticLog.Redact(summary));
    }

    /// <summary>Downloads only approved missing content when requested, then separately materialises verified eligible pointers.</summary>
    public async Task<OperationRecord> ExecuteAsync(LargeFilePlan plan, ApplicationPreferences preferences, string acceptedTrustFingerprint,
        bool approveDownload, CancellationToken cancellationToken)
    {
        var operation = plan.Operation;
        using var ownership = journal.Acquire(operation.Repository);
        using var cacheOwnership = journal.AcquireCache(plan.MediaDirectory);
        if (journal.Read(operation.Repository).Any(value => value.Plan.Identifier == operation.Identifier || value.State is "INTENT" or "REVIEW_REQUIRED"))
            throw new InvalidOperationException("A duplicate or unresolved operation requires inspection before another materialisation.");
        await operations.EnsureSupportedAsync(operation.Repository, preferences, cancellationToken);
        if (acceptedTrustFingerprint != operation.TrustFingerprint || (await operations.TrustAsync(operation.Repository, preferences, cancellationToken)).Fingerprint != operation.TrustFingerprint ||
            await operations.FingerprintAsync(operation.Repository, preferences, operation.Paths, cancellationToken) != operation.StateFingerprint)
            throw new InvalidOperationException("LFS review, selected bytes, revision/index or configuration changed. Re-plan before approving again.");
        var current = await PlanAsync(operation.Repository, preferences, operation.Paths, plan.Remote, cancellationToken);
        if (current.Endpoint != plan.Endpoint || current.MediaDirectory != plan.MediaDirectory || !current.Entries.Select(value => (value.Path, value.ObjectIdentifier, value.Eligible)).SequenceEqual(plan.Entries.Select(value => (value.Path, value.ObjectIdentifier, value.Eligible))))
            throw new InvalidOperationException("LFS endpoint, cache, selection or eligibility changed.");
        var eligible = current.Entries.Where(value => value.Eligible).ToArray();
        if (eligible.Length == 0) throw new InvalidOperationException("No unchanged eligible pointers are selected.");
        if (eligible.Any(value => value.Status == "CORRUPT")) throw new InvalidOperationException("A selected cache object is corrupt and logically quarantined. Its bytes were not removed or replaced; recover through the cache owner.");
        var missing = eligible.Where(value => value.Status == "MISSING").DistinctBy(value => value.ObjectIdentifier).ToArray();
        if (!approveDownload && missing.Length != 0) throw new InvalidOperationException("Required content is not cached. Cached-only made zero network requests; use the separate scoped download approval.");
        if (approveDownload && missing.Length != 0)
        {
            if (string.IsNullOrEmpty(plan.Remote) || string.IsNullOrEmpty(plan.Endpoint)) throw new InvalidOperationException("A reviewed remote and endpoint are required for downloading missing content. Cached-only remains available.");
            var available = new DriveInfo(Path.GetPathRoot(plan.MediaDirectory)!).AvailableFreeSpace;
            if (available < missing.Sum(value => value.Size) + 1024 * 1024) throw new IOException("Insufficient cache-drive space; no transfer was started.");
        }
        var dispatched = operation with { Kind = approveDownload ? "lfs_download" : "lfs_cached" };
        await journal.SaveAsync(new(1, dispatched, "INTENT", "Explicit LFS operation dispatched; inspect files and objects before any retry."));
        using var processObservation = journal.ObserveOwnedProcesses(dispatched);
        diagnostics.Write("INFO", dispatched.Kind, operation.Identifier + ": " + missing.Length + " missing objects; wire transfer size unknown.", operation.Repository.Root);
        try
        {
            if (approveDownload && missing.Length != 0)
            {
                var missingPaths = eligible.Where(value => missing.Any(item => item.ObjectIdentifier == value.ObjectIdentifier)).Select(value => "/" + value.Path);
                var arguments = new List<string>(Prefix(operation.Branch, plan.Remote));
                arguments.AddRange(["-c", "lfs.fetchrecentalways=false", "-c", "lfs.fetchrecentrefsdays=0", "-c", "lfs.fetchrecentcommitsdays=0",
                    "-c", "lfs.fetchrecentremoterefs=false", "-c", "lfs.concurrenttransfers=1", "-c", "lfs.transfer.maxretries=0",
                    "-c", "lfs.activitytimeout=" + preferences.OperationTimeoutSeconds, "lfs", "fetch", "--include=" + string.Join(',', missingPaths), "--exclude=", plan.Remote, operation.BaseCommit]);
                var progressPath = journal.ProgressPath(operation);
                var transfer = await git.RunAsync(operation.Repository.Root, preferences, arguments, cancellationToken,
                    new(Mutation: true, Transfer: true, Environment: new Dictionary<string, string> { ["GIT_LFS_PROGRESS"] = progressPath }, ProgressPath: progressPath, OperationIdentifier: operation.Identifier));
                RepositoryOperations.Success(transfer);
            }
            foreach (var entry in eligible)
                if (await VerifyObjectAsync(entry.CachePath, entry.ObjectIdentifier, entry.Size, cancellationToken) != "VERIFIED_LOCAL")
                    throw new IOException("Required object is still absent or corrupt after transfer: " + entry.ObjectIdentifier);
            // Recheck working pointers and index after the network wait, before any checkout can replace files.
            if (await operations.FingerprintAsync(operation.Repository, preferences, operation.Paths, cancellationToken) != operation.StateFingerprint)
                throw new InvalidOperationException("Working/index state changed during transfer; downloaded objects retained, checkout blocked.");
            var checkout = await git.RunAsync(operation.Repository.Root, preferences, ["lfs", "checkout", "--", .. eligible.Select(value => "/" + value.Path)], cancellationToken, new(Mutation: true, OperationIdentifier: operation.Identifier));
            RepositoryOperations.Success(checkout);
            foreach (var entry in eligible)
                if (await RepositoryOperations.FileFingerprintAsync(RepositoryOperations.LiteralPath(operation.Repository, entry.Path), cancellationToken) != entry.ObjectIdentifier.ToUpperInvariant())
                    throw new IOException("Downloaded/cached object exists but working materialisation was not verified: " + entry.Path);
            if (await operations.IndexAsync(operation.Repository, preferences, cancellationToken) != operation.Index)
                throw new IOException("Index changed during materialisation; preserve state for review.");
            var result = new OperationRecord(1, dispatched, "SUCCEEDED", "Verified requested working content and unchanged index. Other modified/staged paths were excluded.");
            await journal.SaveAsync(result); return result;
        }
        catch (Exception exception)
        {
            var result = new OperationRecord(1, dispatched, "REVIEW_REQUIRED", "Transfer/materialisation interrupted or failed. Valid cache data and all partial state were retained. " + DiagnosticLog.Redact(exception.Message));
            await journal.SaveAsync(result); return result;
        }
    }

    /// <summary>Verifies only selected objects, reusing metadata-bound evidence for unchanged accepted bytes.</summary>
    private async Task<string> VerifyObjectAsync(string path, string identifier, long size, CancellationToken cancellationToken)
    {
        RepositoryOperations.RejectLinks(path);
        if (!File.Exists(path)) return "MISSING";
        var information = new FileInfo(path);
        var evidence = (information.Length, information.LastWriteTimeUtc.Ticks, information.CreationTimeUtc.Ticks, identifier);
        if (_verified.TryGetValue(path, out var prior) && prior == evidence) return "VERIFIED_LOCAL";
        IntegrityChecks++;
        if (information.Length != size || await RepositoryOperations.FileFingerprintAsync(path, cancellationToken) != identifier.ToUpperInvariant())
        { _verified.TryRemove(path, out _); return "CORRUPT"; }
        _verified[path] = evidence;
        return "VERIFIED_LOCAL";
    }

    /// <summary>Requires the exact expected pointer identity and size before considering a file eligible for checkout.</summary>
    private static async Task<bool> IsPointerAsync(string path, string identifier, long size, CancellationToken cancellationToken)
    {
        var text = (await File.ReadAllTextAsync(path, cancellationToken)).Replace("\r\n", "\n");
        return text == $"version https://git-lfs.github.com/spec/v1\noid sha256:{identifier}\nsize {size}\n";
    }

    /// <summary>Reads a fixed environment key without assuming a cache drive, endpoint or remote name.</summary>
    private static string EnvironmentValue(string environment, string name) => environment.Split('\n')
        .SingleOrDefault(line => line.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..].TrimEnd('\r')
        ?? throw new InvalidOperationException("Installed Git LFS did not report " + name + ".");

    /// <summary>Selects the reviewed remote process-locally and disables fallback to other remotes.</summary>
    private static string[] Prefix(string branch, string remote) => ["-c", "branch." + branch + ".remote=" + remote,
        "-c", "remote.lfsdefault=" + remote, "-c", "lfs.remote.autodetect=false", "-c", "lfs.remote.searchall=false"];
}
