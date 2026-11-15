// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Tests actual owned protocol children and fail-closed qualification, without fabricating a native passing receipt.</summary>
    private static async Task ValidationSandboxContractsAsync()
    {
        var root = Path.Combine(_root, "validation_contracts"); Directory.CreateDirectory(root);
        var workspace = Path.Combine(root, "candidate"); var run = Path.Combine(root, "queue", "run"); var profile = Path.Combine(root, "profile");
        Directory.CreateDirectory(workspace); Directory.CreateDirectory(run); Directory.CreateDirectory(profile);
        await File.WriteAllTextAsync(Path.Combine(profile, "config.toml"), "synthetic contract fixture only");
        var policy = new ProcessStartInfo(Environment.ProcessPath!);
        ValidationSandbox.Apply(policy, workspace, run, [Path.Combine(workspace, "bin")], [], [profile, Path.GetDirectoryName(run)!]);
        Assert(policy.ArgumentList.Any(value => value.Contains("network={enabled=false}")) && policy.ArgumentList.Any(value => value.Contains(":minimal")) && !policy.ArgumentList.Any(value => value.Contains(":root")), "Shared policy broadened native read/network scope.");
        await ExpectFailureAsync(() => Task.Run(() => ValidationSandbox.Apply(new(Environment.ProcessPath!), workspace, run, [workspace], [], [])), "Whole candidate root became a writable output.");
        await ExpectFailureAsync(() => Task.Run(() => ValidationSandbox.Apply(new(Environment.ProcessPath!), workspace, run, [Path.Combine(root, "outside")], [], [])), "Outside output was accepted.");
        Assert(!NativeQualification.IsValid(profile, ReviewWorkflow.ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash), "Absent qualification enabled validators.");
        await ValidationQualification.BeginAsync(profile, root);
        var partial = ValidationQualification.RequiredCases.ToDictionary(name => name, _ => "NOT_RUN"); partial["candidate_read"] = "PASSED";
        await ExpectFailureAsync(() => ValidationQualification.RecordVerifiedAsync(profile, partial, root), "Incomplete native verification issued a receipt.");
        Assert(!File.Exists(Path.Combine(profile, "gitflow-validation-qualification.json")), "Partial verification wrote a production receipt.");
        await ValidationQualification.FailAsync(profile);
        Assert(!NativeQualification.IsValid(profile, ReviewWorkflow.ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash), "Failed verification enabled validators.");
        await File.WriteAllTextAsync(Path.Combine(profile, "gitflow-validation-qualification.json"), "{broken");
        Assert(!NativeQualification.IsValid(profile, ReviewWorkflow.ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash), "Damaged qualification enabled validators.");
        ProcessStartInfo Start(string mode)
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root };
            foreach (var argument in new[] { "--validation-protocol-fixture", mode, root }) start.ArgumentList.Add(argument);
            return start;
        }
        await using (var transport = new AppServerTransport(Start("terminal")))
        {
            var result = await ValidationSandbox.CommandAsync(transport, ["synthetic.exe", "literal ; argument"], workspace, run, 1000);
            Assert(result.GetProperty("exitCode").GetInt32() == 7, "Nonzero actual result became a pass.");
            var request = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "command.json"))).RootElement;
            var script = System.Text.Encoding.Unicode.GetString(Convert.FromBase64String(request.GetProperty("command")[5].GetString()!));
            Assert(script.Contains("literal ; argument") && request.GetProperty("env").GetProperty("TEMP").GetString() == run && request.GetProperty("env").GetProperty("CODEX_HOME").ValueKind == JsonValueKind.Null && request.GetProperty("processId").GetString()!.StartsWith("validation_"), "Literal arguments/environment/termination identity changed.");
        }
        var literalArguments = new[] { "", "two words", "embedded\"quote", "trailing\\", "quote'and;[syntax]", "line\nbreak" };
        var wrapped = ValidationSandbox.WrapCommand([Environment.ProcessPath!, "--validation-argv-fixture", root, .. literalArguments], root, run);
        var wrappedStart = new ProcessStartInfo(wrapped[0]) { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true };
        foreach (var argument in wrapped.Skip(1)) wrappedStart.ArgumentList.Add(argument);
        using (var childProcess = new OwnedChildProcess(wrappedStart)) { childProcess.Start(); var output = childProcess.StandardOutput.ReadToEndAsync(); var error = childProcess.StandardError.ReadToEndAsync(); await childProcess.WaitForExitAsync(default); await childProcess.ConfirmStoppedAsync(); await output; await error; Assert(childProcess.ExitCode == 7, "Environment wrapper lost the actual exit status."); }
        var observed = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "argv.json"))).RootElement;
        Assert(observed.GetProperty("arguments").EnumerateArray().Select(value => value.GetString()).SequenceEqual(literalArguments) && observed.GetProperty("temporary").GetString() == run, "Environment wrapper interpreted or altered literal argv/temporary scope.");
        await using (var transport = new AppServerTransport(Start("malformed"))) await ExpectFailureAsync(() => ValidationSandbox.CommandAsync(transport, ["synthetic.exe"], workspace, run, 1000), "Missing terminal evidence was accepted.");
        await using (var transport = new AppServerTransport(Start("cancel")))
        {
            using var cancellation = new CancellationTokenSource();
            var pending = ValidationSandbox.CommandAsync(transport, ["synthetic.exe"], workspace, run, 30000, cancellation.Token);
            var pidFile = Path.Combine(root, "descendant.pid");
            await UntilAsync(() => File.Exists(pidFile), "Actual protocol descendant did not start.");
            var identifier = int.Parse(await File.ReadAllTextAsync(pidFile));
            using var process = Process.GetProcessById(identifier); var ticks = process.StartTime.ToUniversalTime().Ticks;
            Assert(OwnedChildProcess.ContainsProcess(transport.ProcessEvidence, identifier), "Fixture descendant was outside its exact kernel job.");
            cancellation.Cancel();
            try { await pending; throw new InvalidOperationException("Cancellation completed as a successful command."); } catch (OperationCanceledException) { }
            Assert(File.Exists(Path.Combine(root, "terminate.json")) && OwnedChildProcess.IsStopped(transport.ProcessEvidence), "Cancellation did not request named termination and prove owned job stop.");
            Assert(process.HasExited || process.StartTime.ToUniversalTime().Ticks != ticks, "Actual contained descendant survived cancellation.");
        }
    }

    /// <summary>Speaks only synthetic command protocol and deliberately leaves a real contained child after a nominal termination acknowledgement.</summary>
    private static async Task<int> ValidationProtocolFixtureAsync(string[] arguments)
    {
        var mode = arguments[1]; var root = arguments[2];
        while (await Console.In.ReadLineAsync() is { } line)
        {
            using var document = JsonDocument.Parse(line); var value = document.RootElement; var method = value.GetProperty("method").GetString(); var id = value.GetProperty("id").Clone();
            if (method == "command/exec")
            {
                await File.WriteAllTextAsync(Path.Combine(root, "command.json"), value.GetProperty("params").GetRawText());
                if (mode == "cancel")
                {
                    var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = root };
                    child.ArgumentList.Add("--owned-child"); child.ArgumentList.Add(Path.Combine(root, "descendant.pid")); Process.Start(child); continue;
                }
                if (mode == "malformed") await Console.Out.WriteLineAsync(JsonSerializer.Serialize(new { id, result = new { stdout = "synthetic" } }));
                else await Console.Out.WriteLineAsync(JsonSerializer.Serialize(new { id, result = new { exitCode = 7, stdout = "synthetic public output", stderr = "synthetic failure" } }));
            }
            else if (method == "command/exec/terminate")
            {
                await File.WriteAllTextAsync(Path.Combine(root, "terminate.json"), value.GetProperty("params").GetRawText());
                await Console.Out.WriteLineAsync(JsonSerializer.Serialize(new { id, result = new { } }));
            }
            else return 1;
            await Console.Out.FlushAsync();
        }
        return 0;
    }
}
