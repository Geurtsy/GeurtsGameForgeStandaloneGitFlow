// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Exposes a deliberate read-only inspection command; the only output mutation is the caller-selected report file.</summary>
    private static async Task<int> InspectExistingQueueAsync(string[] arguments)
    {
        if (arguments.Length is not (3 or 4)) throw new ArgumentException("Usage: --inspect-existing-queue REPOSITORY REPORT.json [REMOTE]");
        var log = new DiagnosticLog(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(arguments[2]))!, "queue-inspection-logs"));
        var snapshot = await new ExistingWorkQueue(new GitClient(log)).ReadAsync(arguments[1], new ApplicationPreferences(), remote: arguments.Length == 4 ? arguments[3] : null);
        await File.WriteAllTextAsync(arguments[2], JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Observed {snapshot.Requests.Length} external records from {snapshot.CommonDirectory}; no queue execution; scope: {snapshot.Scope}. Report: {arguments[2]}");
        return 0;
    }

    /// <summary>Verifies external queue discovery, exact-object conflicts, linked common storage and isolated remote refresh preserve the real owner's bytes.</summary>
    private static async Task ExistingQueueAsync()
    {
        var root = await RepositoryAsync("existing-queue");
        var source = await GitAsync(root, "rev-parse", "HEAD");
        var id = "request_" + source;
        var queue = Path.Combine(root, ".git", "gameforge_queue"); Directory.CreateDirectory(queue);
        await File.WriteAllTextAsync(Path.Combine(queue, "configuration.json"), "{\"schema\":1,\"workspace_root\":\"C:/synthetic-publisher\",\"runner\":\"never-run.py\",\"token\":\"PRIVATE_NOT_DISPLAYED\"}");
        await File.WriteAllTextAsync(Path.Combine(queue, "state.json"), JsonSerializer.Serialize(new { state = "validating", request = id, pid = 999999, updated_utc = "2026-11-13T00:00:00Z" }));
        var control = await ExistingControlAsync(root, new { schema = 1, id, source, title = "Existing integrated request", state = "integrated", version = "1.2.3", main_commit = source, token = "PRIVATE_NOT_DISPLAYED", commands = new[] { "never execute" }, receipt = new { version = "1.2.3", token = "PRIVATE_NOT_DISPLAYED" } });
        await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/" + id, control);
        var conflicting = await ExistingControlAsync(root, new { schema = 1, id, source, title = "Existing older request", state = "queued" });
        await GitAsync(root, "update-ref", "refs/heads/gameforge/queue/" + id, conflicting);
        var lease = await ExistingControlAsync(root, new { lease_protocol = 1, state = "released", owner = "fixture-owner", host = "fixture-host", updated_utc = "2026-11-13T00:00:00Z" });
        await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/integration-lease", lease);
        var bad = await ExistingControlAsync(root, new { schema = "future-schema", id = "future", source });
        await GitAsync(root, "update-ref", "refs/heads/gameforge/queue/future", bad);
        var linked = Path.Combine(_root, "existing-linked"); await GitAsync(root, "worktree", "add", "-b", "linked", linked);
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "preserved dirty game fixture\n");
        await File.WriteAllTextAsync(Path.Combine(root, ".git", "FETCH_HEAD"), "preserve fetch head\n");
        var before = await FingerprintAsync(root);
        var linkedBefore = await File.ReadAllBytesAsync(Path.Combine(linked, ".git"));
        var adapter = new ExistingWorkQueue(Client("existing"));
        var snapshot = await adapter.ReadAsync(linked, new ApplicationPreferences());
        Assert(snapshot.Requests.Length == 3 && snapshot.Requests.Count(value => value.Identifier == id) == 2, "Existing requests were hidden or divergent exact controls collapsed.");
        Assert(snapshot.Requests.Any(value => value.State == "integrated") && snapshot.Requests.Any(value => value.State == "UNAVAILABLE"), "Completed or unsupported records disappeared.");
        Assert(snapshot.Owner.Contains("released (reported)") && snapshot.Owner.Contains("validating") && snapshot.Owner.Contains("health unknown"), "Lease release, processor stage or health uncertainty was misrepresented.");
        Assert(snapshot.Summary.Contains("remote freshness unknown") && snapshot.Findings.Any(value => value.Contains("Divergent")), "Cache freshness or divergence was concealed.");
        var history = await adapter.HistoryAsync(snapshot, snapshot.Requests.Single(value => value.ControlCommit == conflicting), 0, new ApplicationPreferences());
        Assert(history.Contains(control) && history.Contains(conflicting), "Existing request control lineage was lost or replaced with only its latest projection.");
        Assert(!JsonSerializer.Serialize(snapshot).Contains("PRIVATE_NOT_DISPLAYED") && !JsonSerializer.Serialize(snapshot).Contains("never execute"), "Raw commands or unknown credential fields reached the view.");
        Assert(await FingerprintAsync(root) == before && (await File.ReadAllBytesAsync(Path.Combine(linked, ".git"))).SequenceEqual(linkedBefore), "Queue discovery wrote owner data or linked metadata.");
        var remote = Path.Combine(_root, "existing-remote.git"); Directory.CreateDirectory(remote); await GitAsync(remote, "init", "--bare");
        await GitAsync(root, "remote", "add", "origin", remote);
        await GitAsync(root, "push", "origin", "refs/heads/gameforge/queue/" + id, "refs/heads/gameforge/queue/future");
        before = await FingerprintAsync(root); var remoteBefore = await FingerprintAsync(remote);
        var fresh = await adapter.ReadAsync(root, new ApplicationPreferences(), remote: "origin");
        Assert(fresh.Requests.Length == 2 && fresh.Scope.StartsWith("remote origin explicitly observed"), "Explicit remote observation did not read its advertised exact records.");
        Assert(await FingerprintAsync(root) == before && await FingerprintAsync(remote) == remoteBefore, "Remote inspection changed source refs/FETCH_HEAD/queue or the server.");
        await GitAsync(root, "remote", "set-url", "origin", "ext::must-never-execute");
        await ExpectFailureAsync(() => adapter.ReadAsync(root, new ApplicationPreferences(), remote: "origin"), "Executable transport was accepted.");
        var empty = await RepositoryAsync("existing-empty");
        var none = await adapter.ReadAsync(empty, new ApplicationPreferences());
        Assert(none.Requests.Length == 0 && none.Configuration.Contains("not found") && none.Owner.Contains("no local start/status") && none.Information.Any(value => value.Contains("not a confirmed empty remote")), "Missing/unchecked queue was incorrectly certified empty or running.");
    }

    /// <summary>Creates disposable committed control data without invoking a queue owner or provider.</summary>
    private static async Task<string> ExistingControlAsync(string root, object record)
    {
        await File.WriteAllTextAsync(Path.Combine(root, "request.json"), JsonSerializer.Serialize(record));
        await GitAsync(root, "add", "request.json"); await GitAsync(root, "commit", "-m", "synthetic control record");
        return await GitAsync(root, "rev-parse", "HEAD");
    }
}
