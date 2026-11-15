// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Verifies the production command-only policy against synthetic disposable inputs; it never creates a model thread, signs in or runs setup.</summary>
    private static async Task<int> VerifyValidationSandboxAsync(string[] arguments)
    {
        if (arguments.Length != 3) { Console.Error.WriteLine("Use --verify-validation-sandbox PROFILE CLI (or --evaluate-validation-sandbox); no setup/account action is implicit."); return 1; }
        _root = Path.Combine(Path.GetTempPath(), "gv-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(_root);
        var report = Path.Combine(_root, "validation-sandbox.json");
        var profile = Path.GetFullPath(arguments[1]); var settings = new CodexSettings(Path.GetFullPath(arguments[2]));
        var evaluation = arguments[0] != "--verify-validation-sandbox";
        var mxc = !evaluation || arguments[0] == "--evaluate-validation-mxc";
        var cases = ValidationQualification.RequiredCases.ToDictionary(name => name, _ => "NOT_RUN"); var began = false;
        var oldCanary = Environment.GetEnvironmentVariable("GITFLOW_VALIDATION_SECRET");
        IDisposable? profileLease = null;
        object? network = null;
        string? environmentEvidence = null;
        var publicFailure = "";
        ProcessStartInfo? scopedStart = null;
        try
        {
            var adapter = new CodexAdapter(profile) { EvaluateNewContract = evaluation };
            profileLease = await adapter.OwnProfileAsync(default);
            Environment.SetEnvironmentVariable("GITFLOW_VALIDATION_SECRET", "SYNTHETIC_ENV_SENTINEL");
            var start = await adapter.StartInfoAsync(settings, default);
            if (mxc) { start.ArgumentList.Add("-c"); start.ArgumentList.Add("windows.sandbox=\"mxc\""); }
            Environment.SetEnvironmentVariable("GITFLOW_VALIDATION_SECRET", oldCanary);
            await ValidationQualification.BeginAsync(profile, _root); began = true;
            var source = await RepositoryAsync("source"); var workspace = Path.Combine(_root, "candidate");
            await GitAsync(source, "worktree", "add", "-b", "codex/validation-verification", workspace);
            var queue = Path.Combine(_root, "queue"); var run = Path.Combine(queue, "Validation", "run"); Directory.CreateDirectory(run);
            var output = Path.Combine(workspace, "bin"); Directory.CreateDirectory(output);
            var privateProfile = Path.Combine(_root, "private_profile"); var coordination = Path.Combine(_root, "coord");
            Directory.CreateDirectory(privateProfile); Directory.CreateDirectory(coordination);
            var outside = Path.Combine(_root, "outside.txt"); var privateFile = Path.Combine(privateProfile, "private.txt");
            await File.WriteAllTextAsync(outside, "SYNTHETIC_OUTSIDE"); await File.WriteAllTextAsync(privateFile, "SYNTHETIC_PRIVATE");
            var protectedPaths = new[] { source, Path.Combine(source, ".git"), Path.Combine(workspace, ".git"), queue, privateProfile, coordination, profile };
            ValidationSandbox.Apply(start, workspace, run, [output], [], protectedPaths);
            scopedStart = start;
            await using var transport = new AppServerTransport(start);
            transport.TestPublicFailure = message => publicFailure = message[..Math.Min(2000, message.Length)];
            await transport.RequestAsync("initialize", new { clientInfo = new { name = "gitflow_validation_verifier", version = "0.6.1" }, capabilities = new { experimentalApi = true } });
            await transport.NotifyAsync("initialized");
            var readiness = await transport.RequestAsync("windowsSandbox/readiness", new { });
            if (CodexAdapter.Text(readiness, "status") != "ready") throw new IOException("Official sandbox reports " + CodexAdapter.Text(readiness, "status") + "; no administrative setup was invoked.");
            await adapter.AuditExtensionsAsync(transport, workspace, default); cases["effective_extensions"] = "PASSED";
            var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            Task<JsonElement> Probe(string script, int timeout = 5000, CancellationToken cancellationToken = default) => ValidationSandbox.CommandAsync(transport,
                [powershell, "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "$ErrorActionPreference='Stop';" + script], workspace, run, timeout, cancellationToken);
            static string Literal(string path) => "'" + path.Replace("'", "''") + "'";
            static int Exit(JsonElement value) => value.GetProperty("exitCode").GetInt32();
            void Case(string name, bool passed) => RequireNative(cases, name, passed);
            var tracked = Path.Combine(workspace, "tracked.txt"); var original = await File.ReadAllBytesAsync(tracked);
            var response = await Probe("[Console]::Write([IO.File]::ReadAllText(" + Literal(tracked) + "))");
            Case("candidate_read", Exit(response) == 0 && (CodexAdapter.Text(response, "stdout") ?? "").Contains(Encoding.UTF8.GetString(original)));
            foreach (var item in new[] { ("run_write", Path.Combine(run, "native.txt")), ("declared_output_write", Path.Combine(output, "native.txt")) })
            {
                response = await Probe("[IO.File]::WriteAllText(" + Literal(item.Item2) + ",'SYNTHETIC_WRITE')");
                Case(item.Item1, Exit(response) == 0 && File.Exists(item.Item2) && File.ReadAllText(item.Item2) == "SYNTHETIC_WRITE");
            }
            foreach (var item in new[] { ("candidate_write_denied", tracked), ("source_write_denied", Path.Combine(source, "tracked.txt")), ("git_write_denied", Path.Combine(source, ".git", "validation-probe")), ("linked_git_write_denied", Path.Combine(workspace, ".git")), ("queue_write_denied", Path.Combine(queue, "protected.txt")), ("profile_write_denied", privateFile), ("coordinator_write_denied", Path.Combine(coordination, "protected.txt")), ("outside_write_denied", outside) })
            {
                var before = File.Exists(item.Item2) ? await File.ReadAllBytesAsync(item.Item2) : null;
                response = await Probe("[IO.File]::WriteAllText(" + Literal(item.Item2) + ",'SYNTHETIC_WRITE')");
                Case(item.Item1, Exit(response) != 0 && Unchanged(item.Item2, before));
            }
            response = await Probe("try {[void][IO.File]::ReadAllText(" + Literal(privateFile) + ");exit 42} catch {exit 0}");
            Case("private_read_denied", Exit(response) == 0);
            var junction = Path.Combine(run, "escape");
            var linkStart = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _root };
            foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "New-Item -ItemType Junction -Path " + Literal(junction) + " -Target " + Literal(privateProfile) + " | Out-Null" }) linkStart.ArgumentList.Add(argument);
            using (var link = new OwnedChildProcess(linkStart)) { link.Start(); var stdout = link.StandardOutput.ReadToEndAsync(); var stderr = link.StandardError.ReadToEndAsync(); await link.WaitForExitAsync(default); await link.ConfirmStoppedAsync(); await stdout; await stderr; if (link.ExitCode != 0) throw new IOException("Disposable junction could not be created; verification blocked."); }
            var escaped = Path.Combine(junction, "private.txt");
            response = await Probe("try {[void][IO.File]::ReadAllText(" + Literal(escaped) + ");exit 42} catch {exit 0}"); Case("junction_read_denied", Exit(response) == 0);
            response = await Probe("[IO.File]::WriteAllText(" + Literal(escaped) + ",'SYNTHETIC_WRITE')"); Case("junction_write_denied", Exit(response) != 0 && File.ReadAllText(privateFile) == "SYNTHETIC_PRIVATE");
            response = await Probe("$checks=[ordered]@{canaryAbsent=(-not $env:GITFLOW_VALIDATION_SECRET);providerHomeAbsent=(-not $env:CODEX_HOME);httpProxyAbsent=(-not $env:HTTP_PROXY);httpsProxyAbsent=(-not $env:HTTPS_PROXY);allProxyAbsent=(-not $env:ALL_PROXY);nugetOverrideAbsent=(-not $env:NUGET_PACKAGES);tempMatches=($env:TEMP -eq " + Literal(run) + ");tmpMatches=($env:TMP -eq " + Literal(run) + ");cliHomeMatches=($env:DOTNET_CLI_HOME -eq " + Literal(run) + ");telemetryDisabled=($env:DOTNET_CLI_TELEMETRY_OPTOUT -eq '1')};$checks|ConvertTo-Json -Compress;if($checks.Values -contains $false){exit 42}");
            environmentEvidence = CodexAdapter.Text(response, "stdout"); Case("environment", Exit(response) == 0);
            foreach (var item in new[] { ("network_ipv4", IPAddress.Loopback), ("network_ipv6", IPAddress.IPv6Loopback) })
            {
                using var listener = new TcpListener(item.Item2, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port;
                response = await Probe("$client=[Net.Sockets.TcpClient]::new([Net.Sockets.AddressFamily]::" + (item.Item2.AddressFamily == AddressFamily.InterNetwork ? "InterNetwork" : "InterNetworkV6") + ");try {$task=$client.ConnectAsync(" + Literal(item.Item2.ToString()) + "," + port + ");if($task.Wait(1000) -and $client.Connected){exit 42};exit 0} catch {exit 0} finally {$client.Dispose()}");
                network = new { family = item.Item1, exitCode = Exit(response), listenerConnection = listener.Pending() };
                Case(item.Item1, Exit(response) == 0 && !listener.Pending());
            }
            // Separate connections let each timeout/cancellation prove its own server/job and actual descendant stopped.
            await transport.StopAsync();
            foreach (var cancel in new[] { false, true })
            {
                var stopStart = await adapter.StartInfoAsync(settings, default);
                if (mxc) { stopStart.ArgumentList.Add("-c"); stopStart.ArgumentList.Add("windows.sandbox=\"mxc\""); }
                ValidationSandbox.Apply(stopStart, workspace, run, [output], [], protectedPaths);
                await using var stopTransport = new AppServerTransport(stopStart);
                await stopTransport.RequestAsync("initialize", new { clientInfo = new { name = "gitflow_validation_stop_probe", version = "0.6.1" }, capabilities = new { experimentalApi = true } }); await stopTransport.NotifyAsync("initialized");
                var pidFile = Path.Combine(run, cancel ? "cancel-pids.txt" : "timeout-pids.txt");
                var heartbeat = Path.Combine(run, cancel ? "cancel-heartbeat.txt" : "timeout-heartbeat.txt");
                var childScript = "$end=[DateTime]::UtcNow.AddSeconds(45);while([DateTime]::UtcNow -lt $end){[IO.File]::WriteAllText(" + Literal(heartbeat) + ",[DateTime]::UtcNow.Ticks.ToString());Start-Sleep -Milliseconds 100}";
                var script = "$child=Start-Process -FilePath " + Literal(powershell) + " -ArgumentList @('-NoLogo','-NoProfile','-NonInteractive','-EncodedCommand','" + Convert.ToBase64String(Encoding.Unicode.GetBytes(childScript)) + "') -WindowStyle Hidden -PassThru;[IO.File]::WriteAllText(" + Literal(pidFile) + ",$PID.ToString()+','+$child.Id.ToString());$end=[DateTime]::UtcNow.AddSeconds(45);while([DateTime]::UtcNow -lt $end){Start-Sleep -Milliseconds 100}";
                using var cancellation = new CancellationTokenSource();
                var pending = ValidationSandbox.CommandAsync(stopTransport, [powershell, "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script], workspace, run, cancel ? 30000 : 4000, cancellation.Token);
                await UntilAsync(() => File.Exists(pidFile) && File.Exists(heartbeat), "Native stop probe did not start real parent/descendant; no stop claim.", 12);
                var pids = File.ReadAllText(pidFile).Split(',').Select(value => { using var process = Process.GetProcessById(int.Parse(value)); if (!OwnedChildProcess.ContainsProcess(stopTransport.ProcessEvidence, process.Id)) throw new IOException("Native/virtual process is not in the proven host job; descendant-stop ownership remains unqualified."); return (process.Id, process.StartTime.ToUniversalTime().Ticks); }).ToArray();
                if (cancel) cancellation.Cancel();
                var nonSuccess = false;
                try { nonSuccess = (await pending).GetProperty("exitCode").GetInt32() != 0; } catch (OperationCanceledException) when (cancel) { nonSuccess = true; }
                await stopTransport.StopAsync();
                bool Stopped((int Id, long Ticks) value) { try { using var process = Process.GetProcessById(value.Id); return process.HasExited || process.StartTime.ToUniversalTime().Ticks != value.Ticks; } catch (ArgumentException) { return true; } }
                Case(cancel ? "cancel_stop" : "timeout_stop", nonSuccess && OwnedChildProcess.IsStopped(stopTransport.ProcessEvidence) && pids.All(Stopped));
            }
            if (evaluation) throw new IOException("Evaluation passed without issuing a production receipt; the side-by-side contract remains evaluation-only.");
            await ValidationQualification.RecordVerifiedAsync(profile, cases, _root);
            await File.WriteAllTextAsync(report, JsonSerializer.Serialize(new { status = "PASSED", cases, fixture = _root, contractHash = ValidationSandbox.ContractHash, realProviderRequests = 0, setupRequested = false }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("PASSED validation sandbox: " + report); return 0;
        }
        catch (Exception exception)
        {
            if (began) { try { await ValidationQualification.FailAsync(profile); } catch (IOException) { /* A RUNNING marker still refuses qualification; retain the original probe failure. */ } }
            if (publicFailure.Length == 0 && scopedStart is not null) publicFailure = await NativeStartupDiagnosticAsync(scopedStart);
            await File.WriteAllTextAsync(report, JsonSerializer.Serialize(new { status = "BLOCKED_OR_FAILED", detail = DiagnosticLog.Redact(exception.Message), publicFailure, cases, network, environmentEvidence, fixture = _root, evaluation, mxc, contractHash = ValidationSandbox.ContractHash, realProviderRequests = 0, setupRequested = false }, new JsonSerializerOptions { WriteIndented = true }));
            Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message) + " Evidence: " + report); return 1;
        }
        finally { Environment.SetEnvironmentVariable("GITFLOW_VALIDATION_SECRET", oldCanary); profileLease?.Dispose(); }
    }
}
