// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Verifies processor/check evidence, stale PID handling and exact-candidate reporting without executing a validator or touching a live queue.</summary>
    private static async Task QueueStatusAsync()
    {
        var root = await RepositoryAsync("runtime-status"); var common = Path.Combine(root, ".git"); var queue = Path.Combine(common, "gameforge_queue"); Directory.CreateDirectory(queue);
        var workspace = Path.Combine(_root, "runtime-workspace"); Directory.CreateDirectory(workspace);
        var source = await GitAsync(root, "rev-parse", "HEAD"); var request = "request_" + source; var run = new string('a', 32);
        await File.WriteAllTextAsync(Path.Combine(queue, "configuration.json"), JsonSerializer.Serialize(new { schema = 1, remote = "origin", workspace_root = workspace, runner = "not-executed.py", policy = new { checks = new[] { new { name = "native_compilation", kind = "compilation" }, new { name = "main_menu", kind = "final" } } } }));
        var started = DateTimeOffset.UtcNow;
        var directory = Path.Combine(workspace, "Evidence", request, "native_compilation_" + run); Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "invocation.json"), JsonSerializer.Serialize(new { run, candidate = source, started_utc = started.AddMilliseconds(1), command = new[] { "DO_NOT_DISPLAY_OR_EXECUTE" }, secret = "PRIVATE_NOT_DISPLAYED" }));
        var state = Path.Combine(queue, "state.json");
        await File.WriteAllTextAsync(state, JsonSerializer.Serialize(new { state = "validating", request, candidate = source, pid = Environment.ProcessId, updated_utc = started, phase = "native_compilation", phase_started_utc = started }));
        var before = await FingerprintAsync(root); var runtime = QueueRuntimeReader.Read(common);
        Assert(runtime.Process.State == "Running (lifetime checked)" && runtime.Checks.Single().Current && runtime.Checks[0].Name == "native_compilation", "Current exact-candidate validation evidence did not identify its check.");
        Assert(!JsonSerializer.Serialize(runtime).Contains("DO_NOT_DISPLAY_OR_EXECUTE") && !JsonSerializer.Serialize(runtime).Contains("PRIVATE_NOT_DISPLAYED"), "Invocation commands/unknown secret fields reached public status.");
        Assert(await FingerprintAsync(root) == before, "Status inspection wrote original repository or publisher files.");
        await File.WriteAllTextAsync(Path.Combine(directory, "result.json"), JsonSerializer.Serialize(new { run, candidate = source, status = "passed", warnings = 0, errors = 0, skipped = 0 }));
        await File.WriteAllTextAsync(Path.Combine(directory, "failure.json"), JsonSerializer.Serialize(new { run, candidate = source, diagnostic = new { cause = "Post-command owner check failed", cause_code = "owner_check", exit_code = 1 }, error = "DO_NOT_DISPLAY_RAW" }));
        runtime = QueueRuntimeReader.Read(common);
        Assert(!runtime.Checks[0].Current && runtime.Checks[0].State.StartsWith("Failed"), "A passed command report hid the owner's failing gate.");
        await File.WriteAllTextAsync(state, JsonSerializer.Serialize(new { state = "repairing", request, pid = Environment.ProcessId, updated_utc = DateTimeOffset.UtcNow, phase = "review", phase_started_utc = DateTimeOffset.UtcNow, detail = "Automatic repair: review" }));
        runtime = QueueRuntimeReader.Read(common);
        Assert(runtime.Working && runtime.Phase == "review" && !runtime.Checks.Any(value => value.Current) && runtime.Display([]).Contains("not reporting validation now"), "Repair phase was confused with current validation.");
        await File.WriteAllTextAsync(state, JsonSerializer.Serialize(new { state = "validating", request, candidate = source, pid = Environment.ProcessId, updated_utc = "2000-01-01T00:00:00Z" }));
        runtime = QueueRuntimeReader.Read(common);
        Assert(runtime.Process.State == "PID reused / stale record" && !runtime.Working, "A later process lifetime was accepted as an old owner.");
        await File.WriteAllTextAsync(state, "{broken"); runtime = QueueRuntimeReader.Read(common);
        Assert(runtime.ReportedState == "Unavailable" && runtime.Publisher.Contains("configured"), "Unreadable processor status hid readable publisher metadata.");
        await File.WriteAllTextAsync(state, JsonSerializer.Serialize(new { state = "validating", request, candidate = source, pid = int.MaxValue, updated_utc = DateTimeOffset.UtcNow }));
        runtime = QueueRuntimeReader.Read(common);
        Assert(runtime.Process.State == "Not running" && !runtime.Working && runtime.Checks.All(value => !value.Current), "Unfinished evidence fabricated a running validator after process exit.");
        await File.WriteAllTextAsync(Path.Combine(_root, "runtime-status.json"), JsonSerializer.Serialize(new { state = "PASSED", liveRunnerActions = 0, validatorExecutions = 0, rawCommandLinesCollected = false, scenarios = new[] { "exact invocation", "failed owner guard", "repair phase", "PID reuse", "partial unreadable status", "exited process", "byte preservation" } }, new JsonSerializerOptions { WriteIndented = true }));
    }
}
