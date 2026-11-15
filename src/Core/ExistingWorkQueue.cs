// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Retains an external request's exact control object and reported outcome without creating an executable native task.</summary>
public sealed record ExistingQueueRequest(string Identifier, string Title, string State, string ControlCommit, string References, string Details,
    DateTimeOffset? SubmittedAt = null, string Source = "", string Candidate = "", string[]? Dependencies = null)
{
    /// <summary>Shows task meaning while retaining exact Git identities in detailed reports.</summary>
    public string FriendlyDisplay => $"{Title} · {StatusLabel(State)}\nAdded {SubmittedAt?.ToLocalTime().ToString("d MMM, HH:mm") ?? "at an unknown time"}" + ((Dependencies?.Length ?? 0) > 0 ? $" · Depends on {Dependencies!.Length} other task(s)" : "");
    /// <summary>Translates known recorded states without changing their stored values.</summary>
    public static string StatusLabel(string state) => state switch { "All" => "All tasks", "queued" => "Waiting", "preparing" => "Getting ready", "validating" => "Checking", "repairing" => "Fixing an issue", "publishing" => "Applying changes", "published" => "Published", "integrated" => "Completed", "blocked" => "Needs attention", "validation_failed" => "Checks failed", _ => "Reported status: " + state };
    public string Display => $"{Title} · {State} (reported)\n{Identifier}\nSubmitted {SubmittedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz") ?? "unknown"} · source {Source}\nDependencies: {string.Join(", ", Dependencies ?? [])}\n{References} · control {ControlCommit}";
}

/// <summary>Describes the dated coverage of an existing owner's queue, independently of the desktop's native scheduler.</summary>
public sealed record ExistingQueueSnapshot(string Repository, string CommonDirectory, DateTimeOffset ObservedAt,
    string Scope, ExistingQueueRequest[] Requests, string[] Remotes, string Owner, string Configuration, string[] Findings, string ObjectDirectory = "", QueueRuntimeStatus? Runtime = null)
{
    /// <summary>Retains routine scope/disclaimer notes separately from actionable findings.</summary>
    public string[] Information { get; init; } = [];
    public string Summary => $"Existing repository queue · {Requests.Length} observed records · {Scope}\n{ObservedAt:yyyy-MM-dd HH:mm:ss zzz} · {Repository}\n{Configuration}\n{Owner}\n" + string.Join('\n', Findings.Concat(Information));
}

/// <summary>Discovers GitFlow schema-1 control refs and publisher evidence using Git object reads; never runs repository tooling or acquires its owner.</summary>
public sealed class ExistingWorkQueue(GitClient git)
{
    private const int MaximumRecords = 4096;
    private const int MaximumRecordBytes = 1024 * 1024;
    private static readonly Regex ObjectIdentifier = new("^[0-9a-f]{40}(?:[0-9a-f]{24})?$", RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Fields = ["schema", "id", "title", "summary", "state", "status", "source", "base", "size", "version", "candidate", "main_commit", "submitted_utc", "started_utc", "finished_utc", "completed_utc", "updated_utc", "dependencies", "attempts", "receipt", "checks", "name", "kind", "folder", "run", "warnings", "errors", "skipped", "reused", "pulls", "publisher", "original", "verified_main", "evidence_candidate", "owner", "host", "request", "stage", "process_id", "pid", "lease_protocol", "lease_seconds", "operation"];

    /// <summary>Reads cached refs automatically, or explicitly downloads exact advertised control commits into a disposable bare repository.</summary>
    public async Task<ExistingQueueSnapshot> ReadAsync(string repository, ApplicationPreferences preferences,
        CancellationToken cancellationToken = default, string? remote = null)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(90));
        cancellationToken = deadline.Token;
        var root = await git.ResolveRepositoryAsync(repository, preferences, cancellationToken);
        var common = (await ReadGitAsync(root, preferences, ["rev-parse", "--path-format=absolute", "--git-common-dir"], cancellationToken)).Trim();
        var remotes = Lines(await ReadGitAsync(root, preferences, ["remote"], cancellationToken));
        var observed = DateTimeOffset.Now;
        var findings = new List<string>();
        var configuration = LocalConfiguration(common, findings);
        var processor = LocalProcessor(common, findings);
        var objects = root;
        string rows;
        if (remote is null)
            rows = await ReadGitAsync(root, preferences, ["for-each-ref", "--format=%(objectname) %(refname)", "refs/heads/gameforge/", "refs/remotes/", "refs/heads/codex/queue/", "refs/heads/codex/integration-lock"], cancellationToken);
        else
        {
            if (!remotes.Contains(remote) || !Regex.IsMatch(remote, "^[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}$")) throw new InvalidOperationException("Select an existing remote name.");
            var url = (await ReadGitAsync(root, preferences, ["config", "--get", "remote." + remote + ".url"], cancellationToken)).Trim();
            if (!(Path.IsPathFullyQualified(url) && !url.StartsWith("\\\\", StringComparison.Ordinal) ||
                  Uri.TryCreate(url, UriKind.Absolute, out var address) && address.Scheme == "https" && address.UserInfo.Length == 0 && address.Query.Length == 0 && address.Fragment.Length == 0))
                throw new InvalidOperationException("Queue observation supports an absolute local remote or HTTPS without embedded credentials. Other transports remain unavailable.");
            // No source checkout refs, FETCH_HEAD, index or configuration are written. Only this new observation directory receives objects.
            objects = Path.Combine(Path.GetTempPath(), "gfqo_" + Guid.NewGuid().ToString("N")[..10]);
            if (objects.Length + 100 >= 260) throw new IOException("Choose a shorter Windows temporary directory for queue observation.");
            Directory.CreateDirectory(objects);
            await ReadGitAsync(objects, preferences, ["init", "--bare", "--template="], cancellationToken);
            rows = await ReadGitAsync(objects, preferences, ["ls-remote", "--refs", "--", url, "refs/heads/gameforge/queue/*", "refs/heads/gameforge/integration-lease", "refs/heads/codex/queue/*", "refs/heads/codex/integration-lock"], cancellationToken);
            var advertised = ParseReferences(rows, true);
            foreach (var batch in advertised.Select(value => value.Commit).Distinct().Chunk(16))
                await ReadGitAsync(objects, preferences, ["fetch", "--no-tags", "--no-write-fetch-head", "--no-auto-maintenance", "--depth=1", "--", url, .. batch], cancellationToken);
        }
        var references = ParseReferences(rows, remote is not null);
        if (references.Any(value => value.Name.Contains("/codex/", StringComparison.Ordinal))) findings.Add("Legacy IntegrationQueue refs also exist; their unsupported format remains with its current owner.");
        var requests = new List<ExistingQueueRequest>();
        var modern = references.Where(value => value.Name.Contains("/gameforge/queue/", StringComparison.Ordinal)).ToArray();
        var blobs = await ReadRequestBlobsAsync(objects, preferences, modern.Select(value => value.Commit).Distinct().ToArray(), cancellationToken);
        // Group only identical IDs AND exact objects. Divergent local/remote versions remain separate visible observations.
        foreach (var group in modern.GroupBy(value => (Identifier: value.Name[(value.Name.LastIndexOf('/') + 1)..], value.Commit)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var names = string.Join(", ", group.Select(value => value.Name));
            try
            {
                if (!blobs.TryGetValue(group.Key.Commit, out var content)) throw new InvalidDataException("Missing, unsupported or oversized control record.");
                using var document = ParseDocument(content);
                var record = document.RootElement;
                var identifier = Text(record, "id");
                if (!record.TryGetProperty("schema", out var schema) || !schema.TryGetInt32(out var version) || version != 1 ||
                    !Regex.IsMatch(identifier, "^request_[0-9a-f]{40}$") || identifier != group.Key.Identifier || identifier != "request_" + Text(record, "source") || group.Any(value => !value.Name.EndsWith("/gameforge/queue/" + identifier, StringComparison.Ordinal)))
                    throw new InvalidDataException("Unsupported request schema or identity.");
                var state = Text(record, "state");
                if (state.Length == 0) state = "UNKNOWN";
                var details = JsonSerializer.Serialize(Project(record), new JsonSerializerOptions { WriteIndented = true });
                if (record.TryGetProperty("failure", out var failure) && failure.ValueKind is not (JsonValueKind.Null or JsonValueKind.False))
                    details += "\nFailure reported. Raw diagnostics withheld; inspect retained evidence through the existing owner. Do not resubmit or bypass checks.";
                requests.Add(new(identifier, Clean(Text(record, "title")), Clean(state), group.Key.Commit, names, details,
                    DateTimeOffset.TryParse(Text(record, "submitted_utc"), out var submitted) ? submitted : null, Clean(Text(record, "source")), Clean(Text(record, "candidate")),
                    record.TryGetProperty("dependencies", out var dependencies) && dependencies.ValueKind == JsonValueKind.Array ? dependencies.EnumerateArray().Where(value => value.ValueKind == JsonValueKind.String).Select(value => Clean(value.GetString() ?? "")).ToArray() : []));
            }
            catch (Exception exception) when (exception is InvalidDataException or JsonException or IOException or InvalidOperationException)
            {
                requests.Add(new(group.Key.Identifier, "Unreadable or unsupported existing request", "UNAVAILABLE", group.Key.Commit, names, Clean(exception.Message)));
                findings.Add("Request unavailable at control " + group.Key.Commit + "; original preserved.");
            }
        }
        if (modern.GroupBy(value => value.Name[(value.Name.LastIndexOf('/') + 1)..]).Any(group => group.Select(value => value.Commit).Distinct().Count() > 1))
            findings.Add("Divergent control objects exist for an ID. Both are shown; no winner or current authority was inferred.");
        var leases = new List<string>();
        foreach (var lease in references.Where(value => value.Name.EndsWith("/gameforge/integration-lease", StringComparison.Ordinal)).GroupBy(value => value.Commit))
        {
            try
            {
                using var document = await ReadObjectAsync(objects, preferences, lease.Key, cancellationToken);
                var value = document.RootElement;
                var state = Text(value, "state");
                var supported = value.TryGetProperty("lease_protocol", out var protocol) && protocol.TryGetInt32(out var number) && number == 1 && state is "owned" or "released";
                leases.Add($"Lease {(supported ? state + " (reported)" : "unsupported / unknown")} · owner {Clean(Text(value, "owner"))} · host {Clean(Text(value, "host"))} · stage {Clean(Text(value, "stage"))} · updated {Clean(Text(value, "updated_utc"))} · {lease.Key}");
                if (value.TryGetProperty("work", out var work) && work.ValueKind == JsonValueKind.Object)
                    leases.Add($"Lease-reported work: {Clean(Text(work, "state"))} · phase {Clean(Text(work, "phase"))} · request {Clean(Text(work, "request"))} · candidate {Clean(Text(work, "candidate"))}. This is a dated remote report, not local process proof.");
            }
            catch (Exception exception) when (exception is IOException or JsonException or InvalidOperationException) { leases.Add("Lease observation unavailable; ownership unknown."); }
        }
        var information = new List<string>();
        if (requests.Count == 0) information.Add(remote is null ? "No cached modern request refs found. Refresh the selected remote to check its advertised queue; this is not a confirmed empty remote queue." : "Selected remote advertised no modern request refs at this observation.");
        information.Add("Reported outcomes only: validation artifacts, delivered ancestry, process health and lease expiry are not independently verified. Existing owner retains all execution and publication controls.");
        return new(root, common, observed, remote is null ? "local cached refs; remote freshness unknown" : "remote " + remote + " explicitly observed; exact objects retained in " + objects,
            requests.ToArray(), remotes.ToArray(), string.Join('\n', leases.DefaultIfEmpty("No modern lease observed; owner unknown, acquisition not authorized.")) + "\n" + processor, configuration, findings.Distinct().ToArray(), objects, QueueRuntimeReader.Read(common)) { Information = information.ToArray() };
    }

    /// <summary>Pages the selected exact control lineage from available objects, retaining explicit shallow-history limits and never fetching implicitly.</summary>
    public async Task<string> HistoryAsync(ExistingQueueSnapshot snapshot, ExistingQueueRequest request, int page, ApplicationPreferences preferences, CancellationToken cancellationToken = default)
    {
        if (!snapshot.Requests.Any(value => value.Identifier == request.Identifier && value.ControlCommit == request.ControlCommit) || !ObjectIdentifier.IsMatch(request.ControlCommit)) throw new IOException("Select a request from the current observation.");
        var root = snapshot.ObjectDirectory.Length > 0 ? snapshot.ObjectDirectory : snapshot.Repository;
        var commits = Lines(await ReadGitAsync(root, preferences, ["log", "--first-parent", "--format=%H", "--max-count=100", "--skip=" + Math.Max(0, page) * 100, request.ControlCommit, "--", "request.json"], cancellationToken));
        var blobs = await ReadRequestBlobsAsync(root, preferences, commits, cancellationToken);
        var records = new List<object>();
        foreach (var commit in commits)
        {
            if (!blobs.TryGetValue(commit, out var content)) { records.Add(new { control = commit, state = "UNAVAILABLE" }); continue; }
            try
            {
                using var document = ParseDocument(content);
                if (Text(document.RootElement, "id") == request.Identifier) records.Add(new { control = commit, reported = Project(document.RootElement) });
            }
            catch (Exception exception) when (exception is IOException or JsonException or InvalidOperationException) { records.Add(new { control = commit, state = "UNAVAILABLE" }); }
        }
        return $"Control history page {page + 1}, up to 100 checkpoints. Local available objects only; a shallow remote observation may lack older history. Original refs, records and artifacts remain untouched.\n" + JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Restricts Git transport to noninteractive HTTPS/local reads and suppresses raw record/transport output in diagnostics.</summary>
    private async Task<string> ReadGitAsync(string root, ApplicationPreferences preferences, string[] arguments, CancellationToken cancellationToken, string? input = null)
    {
        var result = await git.RunAsync(root, preferences, ["-c", "core.hooksPath=", "-c", "protocol.allow=never", "-c", "protocol.https.allow=always", "-c", "protocol.file.allow=always", "-c", "credential.interactive=never", "-c", "http.followRedirects=false", "-c", "gc.auto=0", .. arguments], cancellationToken, new(SensitiveOutput: true, Input: input, Environment: new Dictionary<string, string> { ["GIT_NO_REPLACE_OBJECTS"] = "1" }));
        if (result.ExitCode != 0) throw new IOException("Queue inspection failed at " + arguments[0] + " (exit " + result.ExitCode + "). Check repository access through its existing owner; no runner or sign-in was started.");
        return result.StandardOutput;
    }

    /// <summary>Reads exact request blobs in bounded native batches, avoiding one process per historical record.</summary>
    private async Task<Dictionary<string, string>> ReadRequestBlobsAsync(string root, ApplicationPreferences preferences, string[] commits, CancellationToken cancellationToken)
    {
        var result = new Dictionary<string, string>();
        if (commits.Length == 0) return result;
        var specifications = string.Join('\n', commits.Select(value => value + ":request.json")) + "\n";
        var checks = Lines(await ReadGitAsync(root, preferences, ["cat-file", "--batch-check"], cancellationToken, specifications));
        if (checks.Length != commits.Length) throw new InvalidDataException("Incomplete request object inventory.");
        var valid = new List<(string Commit, string Header, int Size)>(); long total = 0;
        for (var index = 0; index < checks.Length; index++)
        {
            var parts = checks[index].Split(' ');
            if (parts.Length != 3 || !ObjectIdentifier.IsMatch(parts[0]) || parts[1] != "blob" || !int.TryParse(parts[2], out var size) || size < 0 || size > MaximumRecordBytes) continue;
            total += size;
            if (total > 16 * 1024 * 1024) throw new InvalidDataException("Queue request inventory exceeds the 16 MiB observation bound; no partial or empty queue accepted.");
            valid.Add((commits[index], checks[index], size));
        }
        for (var index = 0; index < valid.Count;)
        {
            var batch = new List<(string Commit, string Header, int Size)>(); var bytes = 0;
            while (index < valid.Count && batch.Count < 16 && bytes + valid[index].Size <= 2 * 1024 * 1024)
            { batch.Add(valid[index]); bytes += valid[index].Size; index++; }
            var output = Encoding.UTF8.GetBytes(await ReadGitAsync(root, preferences, ["cat-file", "--batch"], cancellationToken, string.Join('\n', batch.Select(value => value.Commit + ":request.json")) + "\n"));
            var position = 0;
            foreach (var value in batch)
            {
                var end = Array.IndexOf(output, (byte)'\n', position);
                if (end < 0 || Encoding.UTF8.GetString(output, position, end - position) != value.Header) throw new InvalidDataException("Control blob batch identity changed.");
                position = end + 1;
                if (position + value.Size >= output.Length || output[position + value.Size] != (byte)'\n') throw new InvalidDataException("Truncated or invalid UTF-8 request blob.");
                result.Add(value.Commit, Encoding.UTF8.GetString(output, position, value.Size)); position += value.Size + 1;
            }
            if (position != output.Length) throw new InvalidDataException("Unexpected trailing control bytes.");
        }
        return result;
    }

    /// <summary>Reads only a bounded request blob addressed by an exact object, never a moving or user-authored revision expression.</summary>
    private async Task<JsonDocument> ReadObjectAsync(string root, ApplicationPreferences preferences, string commit, CancellationToken cancellationToken)
    {
        var specification = commit + ":request.json";
        var size = await ReadGitAsync(root, preferences, ["cat-file", "-s", specification], cancellationToken);
        if (!int.TryParse(size.Trim(), out var length) || length > MaximumRecordBytes) throw new InvalidDataException("Control record exceeds the one MiB inspection bound.");
        return ParseDocument(await ReadGitAsync(root, preferences, ["show", specification], cancellationToken));
    }

    /// <summary>Recognizes only queue and lease namespaces and fails visibly on an excessive inventory.</summary>
    private static (string Commit, string Name)[] ParseReferences(string rows, bool remote)
    {
        var selected = new List<(string Commit, string Name)>();
        foreach (var line in Lines(rows))
        {
            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 || !ObjectIdentifier.IsMatch(parts[0])) throw new InvalidDataException("Malformed queue ref inventory.");
            var name = parts[1];
            var canonical = name.StartsWith("refs/heads/", StringComparison.Ordinal) ? name[11..] :
                !remote && name.StartsWith("refs/remotes/", StringComparison.Ordinal) && name[13..].Contains('/') ? name[(name.IndexOf('/', 13) + 1)..] : "";
            if (!(canonical.StartsWith("gameforge/queue/", StringComparison.Ordinal) || canonical == "gameforge/integration-lease" || canonical.StartsWith("codex/queue/", StringComparison.Ordinal) || canonical == "codex/integration-lock")) continue;
            selected.Add((parts[0], name));
            if (selected.Count > MaximumRecords) throw new InvalidDataException("Queue ref inventory exceeds 4096 records; no partial or empty result was accepted.");
        }
        return selected.OrderBy(value => value.Name, StringComparer.Ordinal).ToArray();
    }

    /// <summary>Reads an ordinary bounded metadata file, including through a linked worktree's common Git directory.</summary>
    private static JsonDocument? LocalRecord(string common, string name)
    {
        var path = Path.Combine(common, "gameforge_queue", name);
        RepositoryOperations.RejectLinks(path);
        if (!File.Exists(path)) return null;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length > MaximumRecordBytes) throw new IOException("Local queue metadata exceeds its inspection bound.");
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return ParseDocument(reader.ReadToEnd());
    }

    /// <summary>Reports local setup as recorded, without executing or trusting the configured runner path.</summary>
    private static string LocalConfiguration(string common, List<string> findings)
    {
        try
        {
            using var document = LocalRecord(common, "configuration.json");
            if (document is null) return "Publisher configuration not found locally; remote ownership remains independent.";
            var value = document.RootElement;
            if (!value.TryGetProperty("schema", out var schema) || !schema.TryGetInt32(out var version) || version != 1) return "Publisher configuration unsupported; preserve it for its owner.";
            return "Publisher configured (recorded only) · workspace " + Clean(Text(value, "workspace_root")) + " · runner " + Clean(Text(value, "runner"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException) { findings.Add("Local publisher configuration unreadable; no defaults substituted."); return "Publisher configuration unavailable."; }
    }

    /// <summary>Distinguishes a missing publisher record from a recorded stage, without claiming a PID proves health.</summary>
    private static string LocalProcessor(string common, List<string> findings)
    {
        try
        {
            using var document = LocalRecord(common, "state.json");
            if (document is null) return "Publisher has no local start/status record; process health unknown.";
            var value = document.RootElement;
            return $"Publisher recorded state: {Clean(Text(value, "state"))} · request {Clean(Text(value, "request"))} · updated {Clean(Text(value, "updated_utc"))}; current process health unknown.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException) { findings.Add("Local publisher status unreadable."); return "Publisher status unavailable; not an empty queue."; }
    }

    /// <summary>Rejects duplicate properties and nonobject control documents instead of guessing their meaning.</summary>
    private static JsonDocument ParseDocument(string text)
    {
        var document = JsonDocument.Parse(text, new JsonDocumentOptions { MaxDepth = 32 });
        if (document.RootElement.ValueKind != JsonValueKind.Object || document.RootElement.EnumerateObject().GroupBy(value => value.Name).Any(group => group.Count() > 1))
        { document.Dispose(); throw new InvalidDataException("Malformed control object or duplicate property."); }
        return document;
    }

    /// <summary>Projects known inert fields only; executable commands, raw diagnostics and credential fields never enter the view.</summary>
    private static object? Project(JsonElement value, int depth = 0) => depth > 7 ? "[deeper evidence omitted]" : value.ValueKind switch
    {
        JsonValueKind.Object => value.EnumerateObject().Where(property => Fields.Contains(property.Name)).GroupBy(property => property.Name).ToDictionary(group => group.Key, group => Project(group.First().Value, depth + 1)),
        JsonValueKind.Array => value.EnumerateArray().TakeLast(16).Select(item => Project(item, depth + 1)).ToArray(),
        JsonValueKind.String => Clean(value.GetString() ?? ""),
        JsonValueKind.Number => value.Clone(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    /// <summary>Extracts text only, preserving unknown shapes as unknown rather than coercing executable data.</summary>
    private static string Text(JsonElement value, string name) => value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? property.GetString() ?? "" : "";

    /// <summary>Splits machine-oriented Git line inventories without interpreting shell syntax.</summary>
    private static string[] Lines(string text) => text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Bounds decoded displayed strings and redacts credential forms and remote addresses.</summary>
    private static string Clean(string value) => DiagnosticLog.Redact(Regex.Replace(new string(value.Take(4000).Where(character => character is '\n' or '\t' || !char.IsControl(character)).ToArray()), @"(?i)(?:https?|ssh)://\S+", "[remote URL omitted]"));
}
