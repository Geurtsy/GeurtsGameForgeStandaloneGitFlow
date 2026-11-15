// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using GeurtsGameForge.GitFlow;
using GeurtsGameForge.GitFlow.Desktop;

/// <summary>Runs nonvisual acceptance scenarios against disposable Git repositories and desktop-owned state.</summary>
internal static partial class Program
{
    private static string _root = "";
    private static int _passed;

    /// <summary>Executes the focused suite, or acts as a deterministic child for process-boundary checks.</summary>
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (arguments.FirstOrDefault() == "--inspect-application-update") return InspectApplicationUpdateAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--verify-existing-publisher") return VerifyExistingPublisherAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--inspect-existing-queue") return InspectExistingQueueAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() is "--verify-validation-sandbox" or "--evaluate-validation-sandbox" or "--evaluate-validation-mxc") return VerifyValidationSandboxAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--validation-protocol-fixture") return ValidationProtocolFixtureAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--validation-argv-fixture") { File.WriteAllText(Path.Combine(arguments[1], "argv.json"), JsonSerializer.Serialize(new { arguments = arguments.Skip(2), temporary = Environment.GetEnvironmentVariable("TEMP") })); return 7; }
        if (arguments.FirstOrDefault() == "--native-validation-check") return NativeValidationCheck(arguments);
        if (arguments.FirstOrDefault() == "--verify-reviewed-validation") return VerifyReviewedValidationAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--review-crash-worker") return ReviewCrashWorkerAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--codex-inspect") return InspectCodexAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--evaluate-codex-inspect") return InspectCodexAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--run-real-smoke") return RunRealSmokeAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--codex-setup") return SetupCodexAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--verify-native-sandbox") return VerifyNativeSandboxAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--evaluate-native-sandbox") return VerifyNativeSandboxAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--evaluate-native-mxc") return VerifyNativeSandboxAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--app-server-fixture") return AppServerFixtureAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--agent-crash-worker") return AgentCrashWorkerAsync(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--queue-worker") return QueueWorker(arguments).GetAwaiter().GetResult();
        if (arguments.FirstOrDefault() == "--queue-submit") { new QueueStore(arguments[1]).Create(JsonSerializer.Deserialize<QueueTask>(File.ReadAllText(arguments[2]))!); return 0; }
        if (arguments.FirstOrDefault() == "--migration-worker")
        {
            MigrationPreview.TestAfterDraft = () => { File.WriteAllText(arguments[4], "draft committed"); Console.In.ReadLine(); };
            MigrationPreview.Rehearse(MigrationPreview.Read(arguments[1]), arguments[2], JsonSerializer.Deserialize<RepositoryIdentity>(File.ReadAllText(arguments[3]))!, arguments[5]); return 0;
        }
        if (arguments.FirstOrDefault() == "--owned-child") { File.WriteAllText(arguments[1], Environment.ProcessId.ToString()); Thread.Sleep(60000); return 0; }
        if (arguments.FirstOrDefault() == "--orphan-parent")
        {
            var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
            child.ArgumentList.Add("--owned-child"); child.ArgumentList.Add(arguments[1]); Process.Start(child); return 0;
        }
        if (arguments.Length == 4 && arguments[0] == "--hold-repository")
        {
            using var ownership = new OperationJournal(arguments[2]).Acquire(new RepositoryIdentity(arguments[1], arguments[1], arguments[1]));
            File.WriteAllText(arguments[3], "owned");
            Console.In.ReadLine();
            return 0;
        }
        if (Environment.GetEnvironmentVariable("GITFLOW_ACCEPTANCE_FORWARD_GIT") is string failureMode)
            return ForwardGit(arguments, failureMode);
        var childMode = Environment.GetEnvironmentVariable("GITFLOW_ACCEPTANCE_CHILD");
        if (childMode is not null && arguments.Contains("--version")) return RunChild(childMode);
        return RunAsync(arguments.FirstOrDefault(value => value.StartsWith("--only="))?[7..]).GetAwaiter().GetResult();
    }

    /// <summary>Creates an owned fixture root and reports each distinct preservation or usability result.</summary>
    private static async Task<int> RunAsync(string? only = null)
    {
        _root = Path.Combine(Path.GetTempPath(), "gitflow-" + Guid.NewGuid().ToString("N")[..10]);
        Directory.CreateDirectory(_root);
        Console.WriteLine("Fixtures: " + _root);
        var checks = new List<(string Name, Func<Task> Run)>
        {
            ("Real Git status, unusual paths, cached default branch and byte preservation", StatusAsync),
            ("Worktree inspection preserves existing checkout and publisher reservation", WorktreesAsync),
            ("Conflicted merge remains visible and untouched", ConflictAsync),
            ("Unborn and detached branches, child folders and invalid repositories", RepositoryEdgesAsync),
            ("Atomic settings, restart, exclusive ownership and damaged/future state preservation", PersistenceAsync),
            ("Redacted durable diagnostics and export", DiagnosticsAsync),
            ("Timeout, cancellation, bounded output and hidden noninteractive children", ProcessBoundariesAsync),
            ("Public app updates, verified downloads and safe restart handoff", ApplicationUpdatesAsync),
            ("Nonvisual native control construction and desktop service workflow", DesktopAsync)
        };
        checks.InsertRange(checks.Count - 1, MilestoneTwoChecks());
        checks.InsertRange(checks.Count - 1, MilestoneThreeChecks());
        checks.InsertRange(checks.Count - 1, MilestoneFourChecks());
        checks.InsertRange(checks.Count - 1, MilestoneFiveChecks());
        checks.Insert(checks.Count - 1, ("Existing queue discovery, linked worktrees, safe remote reads and owner preservation", ExistingQueueAsync));
        checks.Insert(checks.Count - 1, ("Publisher processor status, validation evidence and stale lifetime preservation", QueueStatusAsync));
        if (_publisherFixtureBundle.Length > 0) checks.Add(("Unified publisher official controls, service ownership and task/history preservation", UnifiedPublisherAsync));
        if (only is not null) checks = checks.Where(check => check.Name.Contains(only, StringComparison.OrdinalIgnoreCase)).ToList();
        try
        {
            foreach (var check in checks)
            {
                await check.Run();
                _passed++;
                Console.WriteLine("PASS " + check.Name);
            }
            await File.WriteAllTextAsync(Path.Combine(_root, "acceptance.json"), JsonSerializer.Serialize(new
            {
                version = "0.8.1", passed = _passed, failed = 0, visualChecksPerformed = false,
                operatingSystem = RuntimeInformation.OSDescription, framework = RuntimeInformation.FrameworkDescription,
                checks = checks.Select(check => check.Name)
            }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"{_passed}/{checks.Count} acceptance scenarios passed. Evidence retained at {_root}");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            Console.Error.WriteLine($"FAILED after {_passed} passes. Fixtures preserved at {_root}");
            return 1;
        }
    }

    /// <summary>Checks accurate index/worktree facts without changing HEAD, refs, index or authored files.</summary>
    private static async Task StatusAsync()
    {
        var root = await RepositoryAsync("status");
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "staged\n");
        await GitAsync(root, "add", "tracked.txt");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "unstaged\n");
        await GitAsync(root, "mv", "rename.txt", "renamed file.txt");
        await File.WriteAllTextAsync(Path.Combine(root, "untracked café file.txt"), "new\n");
        await GitAsync(root, "update-ref", "refs/remotes/cache/trunk", "HEAD");
        await GitAsync(root, "symbolic-ref", "refs/remotes/cache/HEAD", "refs/remotes/cache/trunk");
        var before = await FingerprintAsync(root);
        var snapshot = await Client("status").InspectAsync(Registration(root), new ApplicationPreferences());
        Assert(snapshot.Branch == "trunk", "Current branch is wrong.");
        Assert(snapshot.DefaultBranch == "refs/remotes/cache/trunk", "A non-main default branch was not identified.");
        Assert(snapshot.Changes.Single(value => value.Path == "tracked.txt") is { IndexStatus: 'M', WorkingStatus: 'M' }, "Staged and unstaged facts were conflated.");
        Assert(snapshot.Changes.Single(value => value.Path == "renamed file.txt").OriginalPath == "rename.txt", "Rename identity was lost.");
        Assert(snapshot.Changes.Single(value => value.IsUntracked).Path == "untracked café file.txt", "Unusual filename was changed.");
        Assert(GitClient.ParseStatus("?? tab\tand\nnewline.txt\0").Single().Path == "tab\tand\nnewline.txt", "NUL parser lost non-Windows filename characters.");
        Assert(await FingerprintAsync(root) == before, "Inspection changed repository bytes or refs.");
    }

    /// <summary>Reads linked worktrees and observes a reservation without interpreting it as a healthy processor.</summary>
    private static async Task WorktreesAsync()
    {
        var root = await RepositoryAsync("worktrees");
        var linked = Path.Combine(_root, "linked tree");
        await GitAsync(root, "worktree", "add", "-b", "codex/task", linked);
        await File.AppendAllTextAsync(Path.Combine(linked, "tracked.txt"), "unfinished\n");
        var queue = Path.Combine(root, ".git", "gameforge_queue");
        Directory.CreateDirectory(queue);
        await File.WriteAllTextAsync(Path.Combine(queue, "configuration.json"), "{\"schema\":999,\"preserve\":true}");
        var before = await FingerprintAsync(root);
        var snapshot = await Client("worktrees").InspectAsync(Registration(linked), new ApplicationPreferences());
        Assert(snapshot.Worktrees.Count == 2 && snapshot.Worktrees.Any(value => Path.GetFullPath(value.Path) == Path.GetFullPath(linked)), "Linked worktree is missing.");
        Assert(snapshot.QueueObservation.Contains("detected", StringComparison.Ordinal), "Shared reservation was missed.");
        Assert(snapshot.QueueObservation.Contains("not been checked", StringComparison.Ordinal), "Reservation was presented as healthy ownership.");
        Assert(await FingerprintAsync(root) == before, "Worktree inspection modified existing state.");
        Assert((await File.ReadAllTextAsync(Path.Combine(linked, "tracked.txt"))).Contains("unfinished", StringComparison.Ordinal), "Unfinished work was lost.");
    }

    /// <summary>Leaves a real conflicted merge and every conflict marker intact during observation.</summary>
    private static async Task ConflictAsync()
    {
        var root = await RepositoryAsync("conflict");
        await GitAsync(root, "checkout", "-b", "side");
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "side\n");
        await GitAsync(root, "commit", "-am", "side");
        await GitAsync(root, "checkout", "trunk");
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "trunk\n");
        await GitAsync(root, "commit", "-am", "trunk");
        await RunGitAsync(root, ["merge", "side"], expectedExit: 1);
        var before = await FingerprintAsync(root);
        var snapshot = await Client("conflict").InspectAsync(Registration(root), new ApplicationPreferences());
        Assert(snapshot.Changes.Single().IsConflict, "Conflict was not visible.");
        Assert(await FingerprintAsync(root) == before, "Conflicted candidate was changed.");
    }

    /// <summary>Distinguishes empty repositories, detached commits and unavailable paths without inventing success.</summary>
    private static async Task RepositoryEdgesAsync()
    {
        var root = Path.Combine(_root, "unborn");
        Directory.CreateDirectory(root);
        await GitAsync(root, "init", "--initial-branch=development");
        var snapshot = await Client("edges").InspectAsync(Registration(root), new ApplicationPreferences());
        Assert(snapshot.Branch == "development" && snapshot.Commit is null, "Unborn branch was misreported.");
        Assert(snapshot.DefaultBranch.StartsWith("Unknown", StringComparison.Ordinal), "Missing default branch was guessed.");
        var committed = await RepositoryAsync("detached");
        await GitAsync(committed, "checkout", "--detach");
        snapshot = await Client("edges").InspectAsync(Registration(committed), new ApplicationPreferences());
        Assert(snapshot.Branch == "Detached HEAD" && snapshot.Commit is not null, "Detached state was misreported.");
        var child = Path.Combine(committed, "nested"); Directory.CreateDirectory(child);
        Assert(await Client("edges").ResolveRepositoryAsync(child, new ApplicationPreferences()) == committed, "Child folder did not resolve to its root.");
        await ExpectFailureAsync(() => Client("edges").ResolveRepositoryAsync(_root, new ApplicationPreferences()), "Non-repository registration succeeded.");
    }

    /// <summary>Exercises atomic replacement, last-valid backup, restart and fail-closed damaged-state behavior.</summary>
    private static async Task PersistenceAsync()
    {
        var directory = Path.Combine(_root, "settings");
        using (var store = new StateStore(directory))
        {
            var state = store.Load();
            await store.SaveAsync(state);
            var original = await File.ReadAllBytesAsync(store.StatePath);
            await store.SaveAsync(state with { Preferences = state.Preferences with { Appearance = "Light" } });
            Assert((await File.ReadAllBytesAsync(store.StatePath + ".backup")).SequenceEqual(original), "Last valid backup was not retained.");
            var refused = false;
            try { using var competing = new StateStore(directory); }
            catch (IOException) { refused = true; }
            Assert(refused, "A second settings owner was allowed.");
        }
        using (var restarted = new StateStore(directory)) Assert(restarted.Load().Preferences.Appearance == "Light", "Preferences were lost after restart.");
        using (var externalEdit = new StateStore(directory))
        {
            var state = externalEdit.Load();
            await File.WriteAllTextAsync(externalEdit.StatePath, "{\"external\":true}");
            await ExpectFailureAsync(() => externalEdit.SaveAsync(state), "An external settings edit was overwritten.");
            Assert(await File.ReadAllTextAsync(externalEdit.StatePath) == "{\"external\":true}", "External settings bytes were lost.");
        }
        foreach (var invalid in new[] { "{damaged", "{\"SchemaVersion\":999}", "{\"Preferences\":null}", "{\"Repositories\":null}", "{\"unknownFutureField\":true}" })
        {
            var path = Path.Combine(directory, "settings.json");
            await File.WriteAllTextAsync(path, invalid);
            using var damaged = new StateStore(directory);
            await ExpectFailureAsync(() => { damaged.Load(); return Task.CompletedTask; }, "Invalid settings loaded successfully.");
            await ExpectFailureAsync(() => damaged.SaveAsync(new ApplicationState()), "Damaged settings were overwritten.");
            Assert(await File.ReadAllTextAsync(path) == invalid, "Invalid settings bytes were not preserved.");
        }
    }

    /// <summary>Verifies redaction before disk persistence and reloading, plus filtered-log export.</summary>
    private static async Task DiagnosticsAsync()
    {
        var directory = Path.Combine(_root, "diagnostics");
        var diagnostics = new DiagnosticLog(directory);
        const string secret = "ghp_sampleSecret123456789";
        diagnostics.Write("ERROR", "request", "https://person:password@example.com bearer abcdef token=hidden " + secret);
        diagnostics.Write("INFO", "git", "stdout: complete\nstderr: empty", exitCode: 0, durationMilliseconds: 12);
        var reloaded = new DiagnosticLog(directory);
        Assert(reloaded.Recent().Count == 2, "Durable events were lost.");
        var disk = string.Join("", Directory.GetFiles(Path.Combine(directory, "Logs")).Select(File.ReadAllText));
        Assert(!disk.Contains(secret, StringComparison.Ordinal) && !disk.Contains("person:password", StringComparison.Ordinal) && !disk.Contains("abcdef", StringComparison.Ordinal), "Credentials reached the log file.");
        var exported = Path.Combine(directory, "filtered.log");
        await DiagnosticLog.ExportAsync(exported, reloaded.Recent().Where(value => value.Level == "ERROR"));
        Assert((await File.ReadAllTextAsync(exported)).Contains("[REDACTED]", StringComparison.Ordinal), "Redaction was absent from exported history.");
    }

    /// <summary>Checks real child termination, bounded output and noninteractive no-console launch settings.</summary>
    private static async Task ProcessBoundariesAsync()
    {
        var preferences = new ApplicationPreferences { GitExecutable = Environment.ProcessPath!, OperationTimeoutSeconds = 5 };
        var client = Client("process");
        try
        {
            Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_CHILD", "hidden");
            Assert(await client.VersionAsync(preferences) == "git version hidden-noninteractive", "Child inherited a console or interactive credentials.");
            Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_CHILD", "overflow");
            await ExpectFailureAsync(() => client.VersionAsync(preferences), "Truncated command output was accepted.");
            Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_CHILD", "sleep");
            var started = Stopwatch.StartNew();
            await ExpectFailureAsync(() => client.VersionAsync(preferences), "Hung child did not time out.");
            Assert(started.Elapsed.TotalSeconds < 12, "Timed-out child was not cleaned up promptly.");
            using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
            await ExpectFailureAsync(() => client.VersionAsync(preferences, cancellation.Token), "Cancellation was ignored.");
        }
        finally { Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_CHILD", null); }
    }

    /// <summary>Constructs XAML without rendering and exercises the same model used by native controls.</summary>
    private static Task DesktopAsync() => Task.Run(() =>
    {
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();
        using var finished = new CancellationTokenSource();
        Exception? failure = null;
        Dispatcher.UIThread.Post(async () =>
        {
            try { await DesktopWorkflowAsync(); }
            catch (Exception exception) { failure = exception; }
            finally { finished.Cancel(); }
        });
        Dispatcher.UIThread.MainLoop(finished.Token);
        if (failure is not null) throw new InvalidOperationException("Desktop acceptance failed.", failure);
    });

    /// <summary>Exercises controls and asynchronous bindings while the headless dispatcher is running.</summary>
    private static async Task DesktopWorkflowAsync()
    {
        var root = await RepositoryAsync("desktop");
        var directory = Path.Combine(_root, "desktop-state");
        using (var store = new StateStore(directory))
        {
            using var model = new MainViewModel(store, new DiagnosticLog(directory), store.Load(),
                operationJournal: new OperationJournal(Path.Combine(_root, "desktop-coordination")), isolatedConfigurationDirectory: _root);
            var window = new MainWindow { DataContext = model };
            Assert(window.FindControl<ComboBox>("RepositorySelector") is not null, "Repository control did not load.");
            Assert(window.FindControl<SelectableTextBlock>("DiagnosticConsole") is not null, "Persistent console did not load.");
            Assert(window.FindControl<TextBox>("CodexExecutableSetting") is not null, "M4 native adapter controls did not load.");
            Assert(window.FindControl<Expander>("PublisherControlPanel") is not null && window.FindControl<Expander>("NativeArchivePanel") is not null, "Unified publisher/archive controls did not load.");
            Assert(typeof(GitClient).Assembly.GetType("GeurtsGameForge.GitFlow.QueueRunner") is null && window.FindControl<ListBox>("QueueTasks") is null, "Retired native scheduler still ships or has controls.");
            Assert(window.FindControl<Expander>("ExistingQueuePanel") is not null && window.FindControl<ListBox>("ExistingQueueTasks") is not null, "Existing repository queue controls did not load.");
            var activityPanel = window.FindControl<Expander>("DiagnosticsPanel")!;
            Assert(!activityPanel.IsExpanded && !window.FindControl<Expander>("ExistingQueuePanel")!.IsExpanded && !window.FindControl<Expander>("PublisherControlPanel")!.IsExpanded, "Technical/history/action panels crowd the default queue view.");
            activityPanel.IsExpanded = true;
            Assert(window.FindControl<Grid>("WorkspaceGrid")!.RowDefinitions[4].Height.IsAbsolute, "Opening the activity log did not restore its usable height.");
            activityPanel.IsExpanded = false;
            Assert(window.FindControl<Grid>("WorkspaceGrid")!.RowDefinitions[4].Height.IsAuto, "Closing the activity log did not return space to the workspace.");
            Assert(window.FindControl<Expander>("ApplicationUpdatesPanel") is not null && model.ApplicationUpdateStatus.StartsWith("Not checked"), "App updater controls missing or startup contacted GitHub.");
            Assert(model.CodexStatus.StartsWith("Not checked"), "Opening the desktop automatically contacted Codex.");
            model.CodexModels.Add("synthetic-choice");
            window.FindControl<ComboBox>("CodexModelCatalogue")!.SelectedItem = "synthetic-choice";
            Assert(model.CodexModel == "synthetic-choice", "Native model selection was not applied.");
            model.CodexModel = "retained-unavailable-choice"; model.CodexModels.Clear();
            Assert(model.CodexModel == "retained-unavailable-choice", "Catalogue refresh silently erased an unavailable model choice.");
            model.CodexExecutable = Path.Combine(_root, "codex-not-installed.exe");
            await model.CodexActionAsync("check");
            Assert(model.HasError, "Missing optional Codex executable was not surfaced.");
            await model.InitializeAsync();
            await model.RegisterRepositoryAsync(root);
            Assert(!model.HasError && model.Repositories.Count == 1 && model.Branch == "trunk", "No-code repository workflow failed: " + model.ErrorMessage);
            await model.RegisterRepositoryAsync(root);
            Assert(model.Repositories.Count == 1, "Repeated registration duplicated the repository.");
            var externalSource = await GitAsync(root, "rev-parse", "HEAD");
            var externalControl = await ExistingControlAsync(root, new { schema = 1, id = "request_" + externalSource, source = externalSource, title = "External publisher result", state = "integrated" });
            await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/request_" + externalSource, externalControl);
            await model.RefreshAsync();
            Assert(model.ExistingQueueRows.Count == 1 && model.ExistingQueueRows[0].State == "integrated", "Repository refresh did not automatically discover existing completed work.");
            Assert(model.QueueNotice.Length == 0 && !model.HasQueueNotice && model.ExistingQueueStatus.Contains("Reported outcomes only"), "Routine scope information became a warning or disappeared from technical details.");
            model.SelectedExistingQueueRow = model.ExistingQueueRows[0];
            Assert(model.ExistingQueueDetails.Contains(externalControl) && !Directory.Exists(Path.Combine(directory, "Queue")), "External task was imported into native execution or lost its exact control identity.");
            model.ExistingQueueSearch = "no such request";
            Assert(model.ExistingQueueRows.Count == 0 && model.ExistingQueuePageSummary.Contains("of 1 tasks"), "External search hid observation coverage.");
            model.ExistingQueueSearch = "";
            var statusDirectory = Path.Combine(root, ".git", "gameforge_queue"); Directory.CreateDirectory(statusDirectory);
            await File.WriteAllTextAsync(Path.Combine(statusDirectory, "configuration.json"), JsonSerializer.Serialize(new { schema = 1, remote = "origin", workspace_root = Path.Combine(_root, "unstarted-publisher"), runner = "never-execute.py" }));
            await File.WriteAllTextAsync(Path.Combine(statusDirectory, "state.json"), JsonSerializer.Serialize(new { state = "repairing", request = "request_" + externalSource, phase = "review", pid = Environment.ProcessId, updated_utc = DateTimeOffset.UtcNow }));
            await File.WriteAllTextAsync(Path.Combine(statusDirectory, "state.json"), "unreadable fixture status");
            await model.RefreshAsync();
            Assert(model.HasQueueNotice, "An actual unreadable processor status was hidden with informational notes.");
            await File.WriteAllTextAsync(Path.Combine(statusDirectory, "state.json"), JsonSerializer.Serialize(new { state = "repairing", request = "request_" + externalSource, phase = "review", pid = Environment.ProcessId, updated_utc = DateTimeOffset.UtcNow }));
            var later = await ExistingControlAsync(root, new { schema = 1, id = "request_" + externalControl, source = externalControl, title = "Later queued work", state = "queued", submitted_utc = "2026-11-15T02:00:00Z" });
            await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/request_" + externalControl, later);
            var earlier = await ExistingControlAsync(root, new { schema = 1, id = "request_" + later, source = later, title = "Earlier queued work", state = "queued", submitted_utc = "2026-11-15T01:00:00Z" });
            await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/request_" + later, earlier);
            var olderCompleted = await ExistingControlAsync(root, new { schema = 1, id = "request_" + earlier, source = earlier, title = "Older completed work", state = "integrated", submitted_utc = "2026-11-14T00:00:00Z" });
            await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/request_" + earlier, olderCompleted);
            var newestCompleted = await ExistingControlAsync(root, new { schema = 1, id = "request_" + olderCompleted, source = olderCompleted, title = "Newest completed work", state = "integrated", submitted_utc = "2026-11-15T03:00:00Z" });
            await GitAsync(root, "update-ref", "refs/remotes/origin/gameforge/queue/request_" + olderCompleted, newestCompleted);
            await model.RefreshAsync();
            Assert(model.ExistingQueueRows.Select(value => value.Title).SequenceEqual(new[] { "Newest completed work", "Later queued work", "Earlier queued work", "Older completed work", "External publisher result" }), "All tasks/history did not sort newest first with undated entries last.");
            Assert(!model.HasQueueNotice, "A resolved status problem left a stale warning visible.");
            Assert(model.PublisherStatus.Contains("configured") && model.ProcessorStatus.Contains("repairing") && model.ProcessorStatus.Contains("review"), "Publisher and exact processor phase were not independently readable.");
            Assert(model.QueueActivity.Contains("Fixing an issue") && model.QueueActivity.Contains("Reviewing a proposed fix") && !model.QueueActivity.Contains("request_"), "Plain-language activity lost phase meaning or exposed internal IDs.");
            Assert(model.QueuedRequests.All(value => value.FriendlyDisplay.Contains("Waiting") && !value.FriendlyDisplay.Contains("refs/")), "Main task rows expose internal references.");
            Assert(model.QueueLastChecked.Contains("Saved local view") && !model.CanRefreshOnlineQueue, "Queue freshness or online refresh availability was lost.");
            Assert(model.QueuedRequests.Select(value => value.Title).SequenceEqual(new[] { "Earlier queued work", "Later queued work" }), "Waiting queue did not retain submission order.");
            model.ExistingQueueSearch = "no match"; model.ExistingQueueFilter = "integrated";
            Assert(model.QueuedRequests.Count == 2 && model.ProcessorStatus.Contains("review"), "History filtering hid active work or waiting requests.");
            model.SelectedWaitingRequest = model.QueuedRequests[0]; Assert(model.ExistingQueueDetails.Contains("Earlier queued work"), "Waiting-row selection did not expose its exact details.");
            model.ExistingQueueSearch = "";
            model.FriendlyQueueFilter = "Completed";
            await model.RefreshAsync();
            Assert(model.ExistingQueueFilter == "integrated" && model.ExistingQueueRows.Select(value => value.Title).SequenceEqual(new[] { "Newest completed work", "Older completed work", "External publisher result" }), "Completed history lost date order or its status filter on refresh.");
            model.ExistingQueueFilter = "All";
            model.NavigateCommand.Execute("Work Queue");
            await model.ExistingQueueActionAsync("local");
            await model.ExistingQueueActionAsync("review_graceful_stop");
            Assert(model.HasError && !File.Exists(Path.Combine(root, ".git", "gameforge_queue", "stop.json")), "Unconfigured queue control was executed or silently configured.");
            await model.ExistingQueueActionAsync("archive");
            Assert(model.ArchiveRows.Count == 0 && !Directory.Exists(Path.Combine(directory, "Queue")), "Opening missing archive created a native database.");
            // Keep the publisher reservation intact. Standalone Git edit checks use a separate unowned disposable repository.
            root = await RepositoryAsync("desktop-git-edits"); await model.RegisterRepositoryAsync(root);
            model.NavigateCommand.Execute("Changes");
            Assert(model.ShowChanges, "Navigation failed.");
            model.ConsoleLevel = "INFO"; model.ConsoleSearch = "Completed";
            Assert(model.FilteredEvents().All(value => value.Level == "INFO" && value.Message.Contains("Completed", StringComparison.OrdinalIgnoreCase)), "Diagnostic filtering failed.");
            var before = await File.ReadAllTextAsync(store.StatePath);
            model.TimeoutSeconds = "0";
            await model.SavePreferencesAsync();
            Assert(model.HasError && await File.ReadAllTextAsync(store.StatePath) == before, "Invalid preference replaced saved configuration.");
            model.TimeoutSeconds = "60"; model.Appearance = "Light";
            await model.SavePreferencesAsync();
            Assert(!model.HasError, "Valid settings failed: " + model.ErrorMessage);
            await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "desktop selected edit\n");
            await model.RefreshAsync();
            await model.PreviewFileAsync(model.Changes.Single(value => value.Path == "tracked.txt"), false);
            Assert(model.PreviewText.Contains("desktop selected edit"), "Desktop preview was disconnected from the real service.");
            var previewTask = model.PreviewFileAsync(model.Changes.Single(value => value.Path == "tracked.txt"), false);
            model.SelectedRepository = null;
            await previewTask;
            Assert(model.SelectedRepository?.Path == root, "Repository switched while an owned operation was in flight.");
            await model.ReviewGitActionAsync("stage", ["tracked.txt"]);
            Assert(!model.CanApproveGit, "Desktop write was enabled without configuration trust.");
            await model.ReviewConfigurationAsync(); model.AcceptConfigurationTrust();
            Assert(model.CanApproveGit, "Trust review did not enable the exact pending action.");
            await model.ApproveGitActionAsync(); Assert(!model.HasError, "Desktop stage failed: " + model.ErrorMessage);
            model.CommitMessage = "Desktop reviewed commit";
            await model.ReviewGitActionAsync("commit", []); await model.ApproveGitActionAsync();
            Assert(!model.HasError && model.CommitMessage == "", "Desktop commit workflow failed.");
            model.CommitMessage = "Preserve this draft";
            await model.ReviewGitActionAsync("commit", []);
            Assert(model.HasError && model.CommitMessage == "Preserve this draft", "Failed commit review lost its draft.");
            var otherRoot = await RepositoryAsync("desktop-other");
            var originalFingerprint = await FingerprintAsync(root);
            await model.RegisterRepositoryAsync(otherRoot);
            Assert(model.ExistingQueueRows.Count == 0 && model.SelectedExistingQueueRow is null, "Prior repository's external queue survived selection change.");
            Assert(!model.CanApproveGit && model.PreviewLabel == "No preview", "Prior repository review/preview survived a repository change.");
            Assert(await FingerprintAsync(root) == originalFingerprint, "Changing the selected project mutated the previous project.");
            await model.RegisterRepositoryAsync(root);
            window.DataContext = null;
            window.Close();
        }
        using var restarted = new StateStore(directory);
        using var restoredModel = new MainViewModel(restarted, new DiagnosticLog(directory), restarted.Load());
        await restoredModel.InitializeAsync();
        Assert(!restoredModel.HasError && restoredModel.SelectedRepository?.Path == root && restoredModel.Branch == "trunk", "Startup did not reconcile the saved repository.");
        Assert(restoredModel.TimeoutSeconds == "60" && restoredModel.Appearance == "Light", "Saved settings were not restored.");
    }

    /// <summary>Provides deterministic stand-in process behavior without touching a real repository.</summary>
    private static int RunChild(string mode)
    {
        if (mode == "sleep") { Thread.Sleep(30000); return 0; }
        if (mode == "overflow") { Console.Write(new string('x', 5 * 1024 * 1024)); return 0; }
        if (OperatingSystem.IsWindows() && GetConsoleWindow() != IntPtr.Zero) return 3;
        if (Environment.GetEnvironmentVariable("GIT_TERMINAL_PROMPT") != "0" || Environment.GetEnvironmentVariable("GCM_INTERACTIVE") != "Never") return 4;
        Console.WriteLine("git version hidden-noninteractive");
        return 0;
    }

    /// <summary>Creates and commits a tiny fixture with strictly local identity settings.</summary>
    private static async Task<string> RepositoryAsync(string name)
    {
        var root = Path.Combine(_root, name); Directory.CreateDirectory(root);
        await GitAsync(root, "init", "--initial-branch=trunk");
        await GitAsync(root, "config", "user.email", "gitflow-test@example.invalid");
        await GitAsync(root, "config", "user.name", "GitFlow acceptance");
        await GitAsync(root, "config", "commit.gpgsign", "false");
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "original\n");
        await File.WriteAllTextAsync(Path.Combine(root, "rename.txt"), "rename\n");
        await GitAsync(root, "add", "."); await GitAsync(root, "commit", "-m", "fixture");
        return root;
    }

    /// <summary>Builds a client with a fixture-owned diagnostic directory.</summary>
    private static GitClient Client(string name) => new(new DiagnosticLog(Path.Combine(_root, "logs-" + name)), _root);

    /// <summary>Constructs a test registration without persisting it to the user's desktop settings.</summary>
    private static RepositoryRegistration Registration(string path) => new("fixture", "Fixture", path);

    /// <summary>Runs a fixture-only Git command and requires its expected outcome.</summary>
    private static Task<string> GitAsync(string root, params string[] arguments) => RunGitAsync(root, arguments);

    /// <summary>Executes fixture setup directly with finite deadlines and no interactive subprocess windows.</summary>
    private static async Task<string> RunGitAsync(string root, string[] arguments, int expectedExit = 0)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = root, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        start.Environment["GIT_TERMINAL_PROMPT"] = "0"; start.Environment["GCM_INTERACTIVE"] = "Never";
        start.Environment["GIT_CONFIG_NOSYSTEM"] = "1"; start.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(_root, ".gitconfig");
        start.Environment["GIT_LFS_SKIP_SMUDGE"] = "1";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(); var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync(new CancellationTokenSource(TimeSpan.FromSeconds(30)).Token);
        var result = await output; var errors = await error;
        Assert(process.ExitCode == expectedExit, $"Fixture Git failed ({process.ExitCode}): {errors}");
        return result.Trim();
    }

    /// <summary>Fingerprints index, authored bytes, queue records, HEAD and refs to detect inspection side effects.</summary>
    private static async Task<string> FingerprintAsync(string root)
    {
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !path.Contains(Path.DirectorySeparatorChar + "logs" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal).Select(path => path + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))));
        var references = await GitAsync(root, "show-ref", "--head");
        return string.Join("\n", files) + references;
    }

    /// <summary>Fails when an operation claimed success where a visible failure was required.</summary>
    private static async Task ExpectFailureAsync(Func<Task> execute, string message)
    {
        try { await execute(); }
        catch (Exception) { return; }
        throw new InvalidOperationException(message);
    }

    /// <summary>Records a concrete acceptance failure with its cause.</summary>
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    /// <summary>Queries the child console without manipulating windows, focus or desktop input.</summary>
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetConsoleWindow();
}
