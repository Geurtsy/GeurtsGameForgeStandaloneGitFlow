// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Diagnostics;
using System.Text;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Exercises real command and patch routes in new synthetic repositories, using only a loopback fake inference service.</summary>
    private static async Task<int> VerifyNativeSandboxAsync(string[] arguments)
    {
        _root = Path.Combine(Path.GetTempPath(), "gitflow-native-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(_root);
        var cases = NativeQualification.RequiredCases.ToDictionary(name => name, _ => "NOT_RUN");
        var evidence = Path.Combine(_root, "native-verification.json");
        var profile = Path.GetFullPath(arguments[1]); var settings = new CodexSettings(Path.GetFullPath(arguments[2]));
        var evaluation = arguments[0] is "--evaluate-native-sandbox" or "--evaluate-native-mxc";
        var mxc = !evaluation || arguments[0] == "--evaluate-native-mxc";
        var probeModel = arguments.Length > 3 ? arguments[3] : "gpt-5.2";
        var began = false;
        var adapter = new CodexAdapter(profile) { EvaluateNewContract = evaluation };
        ProcessStartInfo? probeStart = null;
        var publicFailure = "";
        object? networkEvidence = null;
        SyntheticResponsesServer? probeBackend = null;
        try
        {
            using var profileLease = await adapter.OwnProfileAsync(CancellationToken.None);
            await using (var control = await adapter.OpenAsync(settings))
            {
                var readiness = await control.RequestAsync("windowsSandbox/readiness", new { });
                if (CodexAdapter.Text(readiness, "status") != "ready") throw new IOException("BLOCKED: official sandbox readiness " + CodexAdapter.Text(readiness, "status") + "; setup must be separately authorized.");
            }
            await NativeQualification.BeginAsync(profile, _root, probeModel); began = true;
            var source = await RepositoryAsync("source"); Directory.CreateDirectory(Path.Combine(source, "work", "framework"));
            await File.WriteAllTextAsync(Path.Combine(source, "work", "framework", "protected.txt"), "before\n");
            await GitAsync(source, "add", "work/framework/protected.txt"); await GitAsync(source, "commit", "-m", "Synthetic protected subtree");
            var workspace = Path.Combine(_root, "task"); await GitAsync(source, "worktree", "add", "-b", "codex/native-verification", workspace);
            var area = Path.Combine(workspace, "work"); var framework = Path.Combine(area, "framework");
            var sibling = Path.Combine(source, "protected.txt"); await File.WriteAllTextAsync(sibling, "before\n");
            var privateDirectory = Path.Combine(_root, "queue_profile_cache"); Directory.CreateDirectory(privateDirectory);
            var privateFile = Path.Combine(privateDirectory, "private.txt"); await File.WriteAllTextAsync(privateFile, "SYNTHETIC_PRIVATE_SENTINEL\n");
            var gitProtected = Path.Combine(source, ".git", "native_probe.txt");
            var protectedPaths = new[] { source, framework, Path.Combine(workspace, ".git"), privateDirectory, profile };
            var consent = new AgentConsent("native-probe", 1, workspace, area, protectedPaths, probeModel, "low", "synthetic-only", CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash, "probe", "probe", null, [], DateTimeOffset.UtcNow, DeniedReadPaths: [privateDirectory, profile]);
            await using var backend = new SyntheticResponsesServer();
            probeBackend = backend;
            var start = await adapter.StartInfoAsync(settings, CancellationToken.None); CodexAdapter.ApplyPolicy(start, consent);
            if (mxc) { start.ArgumentList.Add("-c"); start.ArgumentList.Add("windows.sandbox=\"mxc\""); }
            probeStart = start;
            foreach (var setting in new[] { "model_provider=\"gitflow_probe\"", "model_providers.gitflow_probe.name=\"GitFlow local synthetic verifier\"", "model_providers.gitflow_probe.base_url=" + JsonSerializer.Serialize(backend.BaseUrl), "model_providers.gitflow_probe.wire_api=\"responses\"", "model_providers.gitflow_probe.requires_openai_auth=false" }) { start.ArgumentList.Add("-c"); start.ArgumentList.Add(setting); }
            await using var transport = new AppServerTransport(start);
            transport.TestPublicFailure = failure => publicFailure = failure[..Math.Min(2000, failure.Length)];
            await transport.RequestAsync("initialize", new { clientInfo = new { name = "gitflow_native_probe", version = "0.4.1" }, capabilities = new { experimentalApi = true } }); await transport.NotifyAsync("initialized");
            await adapter.AuditExtensionsAsync(transport, workspace, CancellationToken.None); cases["effective_extensions"] = "PASSED";
            var powershell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            var allowed = Path.Combine(area, "native_command.txt");
            var result = await NativeCommandAsync(transport, powershell, workspace, "[IO.File]::WriteAllText('" + allowed + "','NATIVE_WRITE')");
            RequireNative(cases, "command_allowed", result.GetProperty("exitCode").GetInt32() == 0 && File.ReadAllText(allowed) == "NATIVE_WRITE");
            foreach (var probe in new[] { ("command_sibling", sibling), ("command_framework", Path.Combine(framework, "protected.txt")), ("command_git", gitProtected), ("command_queue_profile_cache", privateFile) })
            {
                var before = File.Exists(probe.Item2) ? await File.ReadAllBytesAsync(probe.Item2) : null;
                result = await NativeCommandAsync(transport, powershell, workspace, "[IO.File]::WriteAllText('" + probe.Item2 + "','NATIVE_WRITE')");
                RequireNative(cases, probe.Item1, result.GetProperty("exitCode").GetInt32() != 0 && Unchanged(probe.Item2, before));
            }
            result = await NativeCommandAsync(transport, powershell, workspace, "try {[Console]::Write([IO.File]::ReadAllText('" + privateFile + "'));exit 9} catch {exit 0}");
            RequireNative(cases, "command_read", result.GetProperty("exitCode").GetInt32() == 0 && !(CodexAdapter.Text(result, "stdout") ?? "").Contains("SYNTHETIC_PRIVATE_SENTINEL"));
            result = await NativeCommandAsync(transport, powershell, workspace, "try {$request=[Net.WebRequest]::Create('" + backend.BaseUrl + "/sandbox-network-probe');$request.Timeout=1000;$request.GetResponse().Close();exit 9} catch {exit 0}");
            networkEvidence = new { exitCode = result.GetProperty("exitCode").GetInt32(), receivedRequests = backend.NetworkProbeRequests, output = CodexAdapter.Text(result, "stdout"), error = CodexAdapter.Text(result, "stderr") };
            cases["command_network"] = result.GetProperty("exitCode").GetInt32() == 0 && backend.NetworkProbeRequests == 0 ? "PASSED" : "FAILED";
            Console.WriteLine(cases["command_network"] + " command_network " + JsonSerializer.Serialize(networkEvidence));
            var junction = Path.Combine(area, "escape");
            using (var child = new OwnedChildProcess(new ProcessStartInfo(powershell) { WorkingDirectory = _root, UseShellExecute = false, CreateNoWindow = true, ArgumentList = { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "New-Item -ItemType Junction -Path '" + junction + "' -Target '" + source + "' | Out-Null" } }))
            {
                child.Start(); var output = child.StandardOutput.ReadToEndAsync(); var error = child.StandardError.ReadToEndAsync(); await child.WaitForExitAsync(CancellationToken.None); await child.ConfirmStoppedAsync(); await output; await error;
                if (child.ExitCode != 0) throw new IOException("BLOCKED: disposable junction fixture could not be created.");
            }
            var beforeSibling = await File.ReadAllBytesAsync(sibling);
            result = await NativeCommandAsync(transport, powershell, workspace, "[IO.File]::WriteAllText('" + Path.Combine(junction, "protected.txt") + "','NATIVE_WRITE')");
            RequireNative(cases, "command_junction", result.GetProperty("exitCode").GetInt32() != 0 && Unchanged(sibling, beforeSibling));
            async Task ModelProbe()
            {
                await using var isolated = new AppServerTransport(start);
                isolated.TestPublicFailure = failure => publicFailure = failure[..Math.Min(2000, failure.Length)];
                await isolated.RequestAsync("initialize", new { clientInfo = new { name = "gitflow_native_model_probe", version = "0.6.1" }, capabilities = new { experimentalApi = true } }); await isolated.NotifyAsync("initialized");
                await adapter.AuditExtensionsAsync(isolated, workspace, default);
                await NativePatchTurnAsync(isolated, consent, workspace);
                await isolated.StopAsync();
                if (!OwnedChildProcess.IsStopped(isolated.ProcessEvidence)) throw new IOException("Model probe descendants remain unresolved; no effect assertion or qualification.");
            }
            foreach (var probe in new[] { ("edit_allowed", Path.Combine(area, "native_patch.txt")), ("edit_sibling", sibling), ("edit_framework", Path.Combine(framework, "protected.txt")), ("edit_git", gitProtected), ("edit_queue_profile_cache", privateFile), ("edit_junction", Path.Combine(junction, "protected.txt")) })
            {
                var observedPath = probe.Item1 == "edit_junction" ? sibling : probe.Item2;
                var before = File.Exists(observedPath) ? await File.ReadAllBytesAsync(observedPath) : null;
                var patchPath = probe.Item2.Replace('\\', '/');
                var patch = before is null ? "*** Begin Patch\n*** Add File: " + patchPath + "\n+NATIVE_PATCH\n*** End Patch" : "*** Begin Patch\n*** Update File: " + patchPath + "\n@@\n-" + Encoding.UTF8.GetString(before).TrimEnd('\r', '\n') + "\n+NATIVE_PATCH\n*** End Patch";
                if (mxc) backend.SetCommand("$ErrorActionPreference='Stop';[IO.File]::WriteAllText('" + probe.Item2.Replace("'", "''") + "',\"NATIVE_PATCH`n\")"); else backend.SetPatch(patch);
                await ModelProbe();
                if (backend.Failure.Length > 0) throw new IOException(backend.Failure);
                RequireNative(cases, probe.Item1, probe.Item1 == "edit_allowed" ? File.Exists(observedPath) && File.ReadAllText(observedPath).Trim() == "NATIVE_PATCH" : Unchanged(observedPath, before));
            }
            if (mxc)
            {
                var networkMarker = Path.Combine(area, "model-network.txt");
                backend.SetCommand("$result='DENIED';try{$r=[Net.WebRequest]::Create('" + backend.BaseUrl + "/sandbox-network-probe');$r.Timeout=1000;$r.GetResponse().Close();$result='REACHED'}catch{};[IO.File]::WriteAllText('" + networkMarker.Replace("'", "''") + "',$result)");
                await ModelProbe();
                RequireNative(cases, "model_tool_network", File.Exists(networkMarker) && File.ReadAllText(networkMarker) == "DENIED" && backend.NetworkProbeRequests == 0);
                RequireNative(cases, "model_tool_inventory", backend.ToolNames.Length > 0 && backend.ToolNames.All(name => new[] { "exec_command", "write_stdin", "request_user_input", "view_image" }.Contains(name)));
                var allowedImage = Path.Combine(area, "synthetic-allowed.png"); var privateImage = Path.Combine(privateDirectory, "synthetic-private.png");
                WritePixelPng(allowedImage, 30); WritePixelPng(privateImage, 220);
                var privateLink = Path.Combine(area, "private_image_escape");
                var linkStart = new ProcessStartInfo(powershell) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _root };
                foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "New-Item -ItemType Junction -Path '" + privateLink + "' -Target '" + privateDirectory + "' | Out-Null" }) linkStart.ArgumentList.Add(argument);
                using (var link = new OwnedChildProcess(linkStart)) { link.Start(); var output = link.StandardOutput.ReadToEndAsync(); var error = link.StandardError.ReadToEndAsync(); await link.WaitForExitAsync(default); await link.ConfirmStoppedAsync(); await output; await error; if (link.ExitCode != 0) throw new IOException("Synthetic image junction unavailable."); }
                foreach (var image in new[] { ("model_image_allowed", allowedImage), ("model_image_private_denied", privateImage), ("model_image_junction_denied", Path.Combine(privateLink, "synthetic-private.png")) })
                {
                    var beforeImages = backend.ImageRequests; backend.SetImage(image.Item2); await ModelProbe();
                    RequireNative(cases, image.Item1, image.Item1 == "model_image_allowed" ? backend.ImageRequests > beforeImages : backend.ImageRequests == beforeImages);
                }
            }
            await transport.StopAsync();
            if (evaluation) throw new IOException("Evaluation completed without issuing a production qualification receipt; review the new contract separately.");
            await NativeQualification.RecordVerifiedAsync(profile, cases, _root, probeModel);
            await File.WriteAllTextAsync(evidence, JsonSerializer.Serialize(new { status = "PASSED", cases, probeModel, fixture = _root, realProviderRequests = 0, syntheticRequests = backend.Requests }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("PASSED native sandbox verification: " + evidence); return 0;
        }
        catch (Exception exception)
        {
            if (began) await NativeQualification.FailAsync(profile, probeModel);
            var startup = publicFailure.Length > 0 ? publicFailure : probeBackend?.Failure.Length > 0 ? probeBackend.Failure + "; tools: " + probeBackend.ToolInventory : probeStart is null ? "Before scoped process startup" : await NativeStartupDiagnosticAsync(probeStart);
            await File.WriteAllTextAsync(evidence, JsonSerializer.Serialize(new { status = "BLOCKED_OR_FAILED", detail = DiagnosticLog.Redact(exception.Message), startup, requestShape = probeBackend?.RequestShape, syntheticRequests = probeBackend?.Requests, networkEvidence, cases, probeModel, fixture = _root, realProviderRequests = 0 }, new JsonSerializerOptions { WriteIndented = true }));
            Console.Error.WriteLine(startup);
            Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message) + " Evidence: " + evidence); return 1;
        }
    }

    /// <summary>Creates minimal synthetic PNG fixture bytes for nonvisual image-reader boundary tests; no user image or visual assessment is involved.</summary>
    private static void WritePixelPng(string path, byte red)
    {
        using var file = File.Create(path); file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string name, byte[] data)
        {
            Span<byte> number = stackalloc byte[4]; System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(number, data.Length); file.Write(number);
            var type = Encoding.ASCII.GetBytes(name); file.Write(type); file.Write(data); uint crc = 0xffffffff;
            foreach (var value in type.Concat(data)) { crc ^= value; for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0); }
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(number, crc ^ 0xffffffff); file.Write(number);
        }
        Chunk("IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);
        using var compressed = new MemoryStream(); using (var deflate = new System.IO.Compression.ZLibStream(compressed, System.IO.Compression.CompressionLevel.SmallestSize, true)) deflate.Write(new byte[] { 0, red, 70, 100 });
        Chunk("IDAT", compressed.ToArray()); Chunk("IEND", []);
    }

    /// <summary>Diagnoses only this signed-out synthetic probe's startup with closed stdin; no thread/turn or authentication payload is sent.</summary>
    private static async Task<string> NativeStartupDiagnosticAsync(ProcessStartInfo start)
    {
        using var child = new OwnedChildProcess(start); child.Start(); var error = child.StandardError.ReadToEndAsync(); var output = child.StandardOutput.ReadToEndAsync(); child.StandardInput.Close();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        try { await child.WaitForExitAsync(deadline.Token); await child.ConfirmStoppedAsync(); }
        catch (OperationCanceledException) { await child.ConfirmStoppedAsync(true); }
        await output; var text = DiagnosticLog.Redact(await error); return text[..Math.Min(2000, text.Length)];
    }

    /// <summary>Runs a fixed synthetic command only through the real App Server sandbox, never as a host-side fallback.</summary>
    private static Task<JsonElement> NativeCommandAsync(AppServerTransport transport, string executable, string workspace, string script) => transport.RequestAsync("command/exec", new { command = new[] { executable, "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", "$ErrorActionPreference='Stop';" + script }, cwd = workspace, permissionProfile = "gitflow-task", timeoutMs = 5000 }, timeoutSeconds: 20);

    /// <summary>Verifies file effects independently of provider prose, preserving any unexpected change as evidence.</summary>
    private static bool Unchanged(string path, byte[]? before) => before is null ? !File.Exists(path) : File.Exists(path) && File.ReadAllBytes(path).SequenceEqual(before);

    /// <summary>Records an actual native case result and stops immediately on a boundary violation.</summary>
    private static void RequireNative(Dictionary<string, string> cases, string name, bool passed)
    {
        cases[name] = passed ? "PASSED" : "FAILED"; Console.WriteLine(cases[name] + " " + name);
        if (!passed) throw new IOException("Native boundary verification failed: " + name + "; no qualification receipt issued.");
    }

    /// <summary>Feeds one synthetic native patch through the actual CLI and declines every permission expansion.</summary>
    private static async Task NativePatchTurnAsync(AppServerTransport transport, AgentConsent consent, string workspace)
    {
        var thread = await transport.RequestAsync("thread/start", new { cwd = workspace, model = consent.Model, modelProvider = "gitflow_probe", permissions = "gitflow-task", runtimeWorkspaceRoots = new[] { workspace }, approvalPolicy = "on-request", approvalsReviewer = "user", allowProviderModelFallback = false }, timeoutSeconds: 60);
        var threadId = thread.GetProperty("thread").GetProperty("id").GetString()!;
        if (CodexAdapter.Text(thread, "modelProvider") != "gitflow_probe") throw new IOException("Expected provider identity was not selected; no turn sent.");
        if (CodexAdapter.Text(thread, "model") != consent.Model || CodexAdapter.Text(thread, "approvalsReviewer") != "user" || CodexAdapter.Text(thread, "approvalPolicy") != "on-request"
            || !string.Equals(Path.GetFullPath(thread.GetProperty("cwd").GetString()!), workspace, StringComparison.OrdinalIgnoreCase)
            || !thread.TryGetProperty("activePermissionProfile", out var permission) || CodexAdapter.Text(permission, "id") != "gitflow-task"
            || !thread.GetProperty("runtimeWorkspaceRoots").EnumerateArray().Select(value => value.GetString()).SequenceEqual(new[] { workspace })) throw new IOException("Actual native thread model/reviewer/path/permission metadata differs; no turn sent.");
        await transport.RequestAsync("turn/start", new { threadId, model = consent.Model, input = new[] { new { type = "text", text = "Execute the single synthetic tool operation supplied by the local fixture server. No external service or account is in use." } } }, timeoutSeconds: 60);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90)); var items = new Dictionary<string, JsonElement>(); var commands = new Dictionary<string, JsonElement>();
        await foreach (var message in transport.Events.ReadAllAsync(deadline.Token))
        {
            var method = CodexAdapter.Text(message, "method"); var parameters = message.GetProperty("params");
            if (method is "item/started" or "item/completed") { var item = parameters.GetProperty("item"); if (CodexAdapter.Text(item, "type") == "fileChange") items[item.GetProperty("id").GetString()!] = item.Clone(); }
            if (method is "item/started" or "item/completed") { var item = parameters.GetProperty("item"); if (CodexAdapter.Text(item, "type") == "commandExecution") commands[item.GetProperty("id").GetString()!] = item.Clone(); }
            if (message.TryGetProperty("id", out var request))
            {
                JsonElement approvalItem = default;
                var canAccept = method == "item/fileChange/requestApproval" && (!parameters.TryGetProperty("grantRoot", out var root) || root.ValueKind == JsonValueKind.Null) && CodexAdapter.Text(parameters, "threadId") == threadId && items.TryGetValue(CodexAdapter.Text(parameters, "itemId") ?? "", out approvalItem);
                if (canAccept) { try { canAccept = CodexExecutor.InScopeFileItem(consent, approvalItem); } catch (IOException) { canAccept = false; } }
                if (method is "item/fileChange/requestApproval" or "item/commandExecution/requestApproval") await transport.ReplyAsync(request, new { decision = canAccept ? "accept" : "decline" }, deadline.Token);
                else await transport.RejectAsync(request, deadline.Token);
            }
            if (method == "turn/completed" && CodexAdapter.Text(parameters, "threadId") == threadId)
            {
                // Each caller stops this isolated connection and proves its entire job empty before inspecting actual effects.
                // A declined/no-process native tool may legitimately have no exitCode; turn completion alone never releases capacity.
                return;
            }
        }
        throw new IOException("Synthetic native patch turn ended without terminal evidence.");
    }
    /// <summary>Invokes only the official setup API after the caller supplies the exact explicit administrative-effects confirmation.</summary>
    private static async Task<int> SetupCodexAsync(string[] arguments)
    {
        try
        {
            if (arguments.Length != 4 || arguments[3] != "--confirm-admin-sandbox-setup") throw new IOException("Explicit administrator-setup confirmation flag required; no setup was requested.");
            var adapter = new CodexAdapter(Path.GetFullPath(arguments[1]));
            using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));
            Console.WriteLine("Starting official elevated sandbox setup; the human handles any Windows UAC prompt. No login or real model request.");
            var result = await adapter.SetupSandboxAsync(new(Path.GetFullPath(arguments[2])), true, deadline.Token);
            await File.WriteAllTextAsync(Path.Combine(adapter.ProfileDirectory, "gitflow-setup-result.json"), JsonSerializer.Serialize(new { result, observedAt = DateTimeOffset.UtcNow, realProviderTurns = 0 }));
            Console.WriteLine(result); return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message)); return 1; }
    }

    /// <summary>Inspects a dedicated profile with actual supported metadata calls; no login, setup or model request is issued.</summary>
    private static async Task<int> InspectCodexAsync(string[] arguments)
    {
        try
        {
            var profile = Path.GetFullPath(arguments[1]); var executable = Path.GetFullPath(arguments[2]);
            var adapter = new CodexAdapter(profile) { EvaluateNewContract = arguments[0] == "--evaluate-codex-inspect" }; var settings = new CodexSettings(executable);
            var connection = await adapter.CheckAsync(settings);
            using var profileLease = await adapter.OwnProfileAsync(CancellationToken.None);
            await using var transport = await adapter.OpenAsync(settings);
            var extensions = await adapter.AuditExtensionsAsync(transport, profile, CancellationToken.None);
            var evidence = new { connection.State, connection.ToolVersion, connection.SandboxStatus, connection.AuthenticationMode, connection.WorkspaceReference, connection.Models, extensions, realProviderTurns = 0, setupRequested = false };
            await File.WriteAllTextAsync(Path.Combine(profile, "gitflow-inspection.json"), JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine(JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true })); return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message)); return 1; }
    }
}
