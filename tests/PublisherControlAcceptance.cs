// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    private static string _publisherFixturePython = "", _publisherFixtureBundle = "";

    /// <summary>Selects an explicit installed Python and read-only source bundle; all execution uses newly copied disposable owners.</summary>
    private static Task<int> VerifyExistingPublisherAsync(string[] arguments)
    {
        if (arguments.Length != 3) throw new ArgumentException("Usage: --verify-existing-publisher ABSOLUTE_PYTHON OFFICIAL_MODULE_FOLDER");
        _publisherFixturePython = arguments[1]; _publisherFixtureBundle = arguments[2];
        return RunAsync("Unified publisher");
    }

    /// <summary>Exercises the actual configured backend in synthetic local Git fixtures, including persistent service ownership and complete archive preservation.</summary>
    private static async Task UnifiedPublisherAsync()
    {
        var root = await RepositoryAsync("publisher-control");
        await File.WriteAllTextAsync(Path.Combine(root, "version.txt"), "0.1.0\n"); await GitAsync(root, "add", "version.txt"); await GitAsync(root, "commit", "-m", "synthetic version");
        var remote = Path.Combine(_root, "publisher-remote.git"); Directory.CreateDirectory(remote); await GitAsync(remote, "init", "--bare");
        await GitAsync(root, "remote", "add", "origin", remote); await GitAsync(root, "push", "origin", "HEAD:refs/heads/main");
        var bundle = Path.Combine(_root, "publisher-modules"); Directory.CreateDirectory(bundle);
        foreach (var file in Directory.GetFiles(_publisherFixtureBundle, "GitFlow*.py")) File.Copy(file, Path.Combine(bundle, Path.GetFileName(file)));
        var prepare = Path.Combine(_root, "prepare-publisher.py");
        using (var resource = typeof(Program).Assembly.GetManifestResourceStream("GitFlow.Acceptance.PreparePublisherFixture.py")!)
        using (var target = File.Create(prepare)) await resource.CopyToAsync(target);
        var workspace = Path.Combine(Path.GetPathRoot(_root)!, "gfq_" + Guid.NewGuid().ToString("N")[..10]);
        await FixturePythonAsync([prepare, root, bundle, workspace]);
        var configurationPath = Path.Combine(root, ".git", "gameforge_queue", "configuration.json");
        using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configurationPath)); var deployed = config.RootElement.GetProperty("runner").GetString()!;
        var configBytes = await File.ReadAllBytesAsync(configurationPath); var ownershipBytes = await File.ReadAllBytesAsync(Path.Combine(workspace, "ownership.json"));
        var originalRefs = await GitAsync(remote, "show-ref");
        var historical = originalRefs.Split('\n').Single(line => line.Contains("gameforge/queue/")).Split(' ')[0];
        var receipt = await GitAsync(remote, "show", historical + ":receipt.json");
        var controller = new ExistingQueueControl(Client("publisher-control"), Path.Combine(_root, "publisher-actions"));
        var preferences = new ApplicationPreferences();
        var stop = Path.Combine(root, ".git", "gameforge_queue", "stop.json");
        var beforeReview = await FingerprintAsync(root);
        var plan = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "request-stop");
        Assert(await FingerprintAsync(root) == beforeReview, "Review changed owner/task/configuration bytes.");
        await ExpectFailureAsync(() => controller.ExecuteAsync(plan, preferences, false), "Unapproved owner control dispatched.");
        Assert(!File.Exists(stop), "Review/declined action wrote the stop marker.");
        var requested = await controller.ExecuteAsync(plan, preferences, true);
        Assert(requested.State == "STOP_REQUESTED" && File.Exists(stop), "Actual owner graceful stop request failed.");
        await ExpectFailureAsync(() => controller.ExecuteAsync(plan, preferences, true), "Consumed owner action was dispatched twice.");
        var resume = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "resume-service");
        var resumed = await controller.ExecuteAsync(resume, preferences, true);
        Assert(resumed.State == "ready_to_start" && !File.Exists(stop), "Stopped-owner marker did not clear through the official backend.");
        var stale = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "request-stop");
        await File.AppendAllTextAsync(configurationPath, " \n");
        await ExpectFailureAsync(() => controller.ExecuteAsync(stale, preferences, true), "Changed configuration executed under stale approval.");
        await File.WriteAllBytesAsync(configurationPath, configBytes);
        var moduleStale = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "request-stop");
        var moduleBytes = await File.ReadAllBytesAsync(deployed); await File.AppendAllTextAsync(deployed, "\n# fixture tamper\n");
        await ExpectFailureAsync(() => controller.ExecuteAsync(moduleStale, preferences, true), "Changed runner executed under stale approval.");
        await File.WriteAllBytesAsync(deployed, moduleBytes);
        int? serviceId = null;
        try
        {
            var start = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "start-service");
            var launched = await controller.ExecuteAsync(start, preferences, true); serviceId = launched.ProcessIdentifier;
            var ownedServiceId = serviceId ?? throw new IOException("Fixture service PID missing.");
            Assert(launched.State == "LAUNCH_REQUESTED" && serviceId is not null, "Actual configured publisher did not remain running: " + launched.Detail + " " + launched.EvidenceDirectory);
            await UntilAsync(() => File.Exists(Path.Combine(root, ".git", "gameforge_queue", "state.json")), "Existing service did not report state.");
            using (var process = Process.GetProcessById(ownedServiceId)) Assert(!process.HasExited && process.MainWindowHandle == IntPtr.Zero, "Publisher failed independent/background lifetime.");
            var duplicate = await controller.ExecuteAsync(await controller.ReviewAsync(root, preferences, _publisherFixturePython, "start-service"), preferences, true);
            await UntilAsync(() => duplicate.ProcessIdentifier is null || ProcessExited(duplicate.ProcessIdentifier.GetValueOrDefault()), "Duplicate fixture launch did not exit under the existing owner's lock.");
            using (var refused = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(duplicate.EvidenceDirectory, "outcome.json"))))
                Assert(refused.RootElement.GetProperty("state").GetString() == "FAILED" && !ProcessExited(ownedServiceId), "Existing service ownership did not refuse a duplicate while preserving its owner.");
            await ExpectFailureAsync(() => controller.ExecuteAsync(resume with { Identifier = Guid.NewGuid().ToString("N") }, preferences, true), "Live service was resumed through its held lock.");
            var stopped = await controller.ExecuteAsync(await controller.ReviewAsync(root, preferences, _publisherFixturePython, "request-stop"), preferences, true);
            Assert(stopped.State == "STOP_REQUESTED", "Running fixture did not receive graceful stop.");
            await UntilAsync(() => ProcessExited(ownedServiceId), "Actual existing service did not stop gracefully.");
        }
        finally
        {
            if (serviceId is int cleanupId && !ProcessExited(cleanupId))
            {
                await controller.ExecuteAsync(await controller.ReviewAsync(root, preferences, _publisherFixturePython, "request-stop"), preferences, true);
                await UntilAsync(() => ProcessExited(cleanupId), "Disposable service cleanup failed; fixture retained.");
            }
        }
        Assert(await GitAsync(remote, "show-ref") == originalRefs && await GitAsync(remote, "show", historical + ":receipt.json") == receipt, "Service controls changed preexisting task refs/history/artifacts.");
        var staleSource = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "submit", "Synthetic source review", "Bind exact source before it advances", "patch");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "synthetic new committed source\n"); await GitAsync(root, "add", "tracked.txt"); await GitAsync(root, "commit", "-m", "synthetic queued source");
        await ExpectFailureAsync(() => controller.ExecuteAsync(staleSource, preferences, true), "An advanced HEAD was submitted under an older source review.");
        var source = await GitAsync(root, "rev-parse", "HEAD");
        var submission = await controller.ReviewAsync(root, preferences, _publisherFixturePython, "submit", "Synthetic requested work", "Disposable content; no provider or game data", "patch");
        var submitted = await controller.ExecuteAsync(submission, preferences, true);
        Assert(submitted.State == "SUBMITTED", "Actual official submission failed.");
        var submittedRef = await GitAsync(remote, "rev-parse", "refs/heads/gameforge/queue/request_" + source);
        var repeated = await controller.ExecuteAsync(await controller.ReviewAsync(root, preferences, _publisherFixturePython, "submit", "Same exact source", "Repeated explicit review; keep original request", "patch"), preferences, true);
        Assert(repeated.State == "SUBMITTED" && await GitAsync(remote, "rev-parse", "refs/heads/gameforge/queue/request_" + source) == submittedRef, "Exact-source idempotency changed/duplicated the existing request.");
        Assert((await File.ReadAllBytesAsync(configurationPath)).SequenceEqual(configBytes) && (await File.ReadAllBytesAsync(Path.Combine(workspace, "ownership.json"))).SequenceEqual(ownershipBytes), "Owner configuration/workspace marker was rewritten.");
        Assert(await GitAsync(remote, "show", historical + ":receipt.json") == receipt && await GitAsync(remote, "rev-parse", "refs/heads/main") != source, "History changed or task was integrated instead of only submitted.");
        var desktopDirectory = Path.Combine(_root, "publisher-desktop");
        using (var desktopState = new StateStore(desktopDirectory))
        {
            using var model = new GeurtsGameForge.GitFlow.Desktop.MainViewModel(desktopState, new DiagnosticLog(desktopDirectory), desktopState.Load(),
                operationJournal: new OperationJournal(Path.Combine(_root, "publisher-desktop-journal")), isolatedConfigurationDirectory: _root);
            await model.InitializeAsync(); await model.RegisterRepositoryAsync(root);
            model.PublisherPython = _publisherFixturePython; model.PublisherTitle = "Same reviewed source from desktop"; model.PublisherSummary = "Preserve the exact existing request and show it after acknowledgement";
            await model.ExistingQueueActionAsync("review_submit");
            Assert(!model.HasError && model.PublisherReview.Contains(source), "Desktop did not prepare the actual existing owner's source review: " + model.ErrorMessage);
            model.PublisherConfirmed = true; await model.ExistingQueueActionAsync("execute");
            Assert(!model.HasError && model.PublisherReview.StartsWith("SUBMITTED") && model.ExistingQueueRows.Any(row => row.Identifier == "request_" + source), "Desktop submission failed to show its acknowledged remote request: " + model.ErrorMessage);
            Assert(!Directory.Exists(Path.Combine(desktopDirectory, "Queue")) && await GitAsync(remote, "rev-parse", "refs/heads/gameforge/queue/request_" + source) == submittedRef, "Desktop created a native queue or duplicated the existing request.");
        }
        var nativeDirectory = Path.Combine(_root, "former-native");
        var old = new QueueStore(Path.Combine(nativeDirectory, "Queue"));
        old.Create(new("preserved_task", "preserved_request", "inspect", "Preserved native draft", "Synthetic old instructions", "Old acceptance", new(root, Path.Combine(root, ".git"), Path.Combine(root, ".git"))));
        old.Submit("preserved_task", old.Task("preserved_task").RecordVersion);
        var archiveBefore = Directory.GetFiles(Path.Combine(nativeDirectory, "Queue")).ToDictionary(path => path, path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        var archive = new NativeQueueArchive(nativeDirectory); var archived = archive.Read(); var history = archive.History("preserved_task", 0);
        Assert(archived.Single().State == "QUEUED" && history.Contains("QUEUED") && old.Task("preserved_task").State == "QUEUED", "Former tasks/history were lost, cancelled or resumed.");
        Assert(archiveBefore.All(pair => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair.Key))) == pair.Value) && Directory.GetFiles(Path.Combine(nativeDirectory, "Queue")).Length == archiveBefore.Count, "Archive read wrote original database or sidecars.");
        Assert(typeof(GitClient).Assembly.GetType("GeurtsGameForge.GitFlow.QueueRunner") is null, "Native scheduler still exists in the production assembly.");
        await File.WriteAllTextAsync(Path.Combine(_root, "unified-publisher.json"), JsonSerializer.Serialize(new { state = "PASSED", root, remote, workspace, deployed, bundleHash = plan.BundleHash, historical, historicalReceiptPreserved = true, configPreserved = true, sourceSubmitted = source, request = "request_" + source, liveRunnerActions = 0, providerRequests = 0, nativeSchedulerInProduct = false, realOfficialBackend = true, controls = new[] { "review", "request-stop", "resume-service", "start-service", "submit" }, serviceId }, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>Checks only the process created by this disposable service test.</summary>
    private static bool ProcessExited(int identifier) { try { using var process = Process.GetProcessById(identifier); return process.HasExited; } catch (ArgumentException) { return true; } }

    /// <summary>Executes fixture preparation under an owned hidden job using isolated Python imports.</summary>
    private static async Task FixturePythonAsync(string[] arguments)
    {
        var start = new ProcessStartInfo(_publisherFixturePython) { WorkingDirectory = _root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "-I", "-S", "-B" }.Concat(arguments)) start.ArgumentList.Add(argument);
        start.Environment["GIT_TERMINAL_PROMPT"] = "0"; start.Environment["GCM_INTERACTIVE"] = "Never";
        using var process = new OwnedChildProcess(start); process.Start(); process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEndAsync(); var errors = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        await process.WaitForExitAsync(timeout.Token); await process.ConfirmStoppedAsync();
        Assert(process.ExitCode == 0, "Disposable publisher setup failed: " + await errors + await output);
    }
}
