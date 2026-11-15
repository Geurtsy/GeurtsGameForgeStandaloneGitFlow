// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Lists queue-specific preservation, ownership, crash and migration boundaries.</summary>
    private static IEnumerable<(string Name, Func<Task> Run)> MilestoneThreeChecks() =>
    [
        ("M3 Durable revisions, duplicate requests, dependencies and unavailable agents", QueueRecordsAsync),
        ("M3 Real serial inspection/worktree, pause, cancellation and shared manual gate", QueueBuiltInsAsync),
        ("M3 Cross-process ownership, alternate stores, crash before dispatch and after effect", QueueCrashesAsync),
        ("M3 Owned orphan child containment, cancellation and unrelated preservation", QueueChildrenAsync),
        ("M3 Pause at admission, active cancellation and completion race", QueueControlRacesAsync),
        ("M3 Cancellation during owned process and capped transient read retry", QueueProcessCancellationAsync),
        ("M3 Busy/full/denied/corrupt/newer stores, consistent backup upgrade restore", QueueStorageAsync),
        ("M3 Legacy preview rehearsal repeat, dependencies, unknowns and source drift", QueueMigrationAsync)
        ,("M3 Cross-process request uniqueness, result-write failure and large history", QueueAdditionalBoundariesAsync)
        ,("M3 Queued/manual contention, legacy/headless gates and dependency failures", QueueAdmissionGatesAsync)
    ];

    /// <summary>Constructs only fixture-owned queue state and shared coordination.</summary>
    private static (QueueStore Store, QueueRunner Runner, RepositoryOperations Operations, OperationJournal Journal) QueueServices(string name, ApplicationPreferences? preferences = null)
    {
        var directory = Path.Combine(_root, "queue_data_" + name); var log = new DiagnosticLog(Path.Combine(directory, "logs"));
        var git = new GitClient(log, _root); var journal = new OperationJournal(Path.Combine(_root, "queue_coord_" + name));
        var operations = new RepositoryOperations(git, log, journal); var store = new QueueStore(Path.Combine(directory, "state"));
        return (store, new QueueRunner(store, git, operations, journal, preferences ?? new(), log), operations, journal);
    }

    /// <summary>Creates a bounded explicit fixture task without approving or starting it.</summary>
    private static QueueTask Draft(QueueStore store, RepositoryIdentity repository, string kind = "inspect", string? identifier = null)
    {
        identifier ??= Guid.NewGuid().ToString("N"); return store.Create(new(identifier, identifier, kind, "Fixture " + kind, "Plain text <script>inert</script>", "Verify actual task-kind outcome", repository));
    }

    /// <summary>Checks durable state, graph atomicity, stale revisions, unavailable capabilities and deduplication.</summary>
    private static async Task QueueRecordsAsync()
    {
        var root = await RepositoryAsync("queue_records"); var services = QueueServices("records"); using var runner = services.Runner;
        var store = services.Store; var repository = await services.Operations.IdentityAsync(root, new(), default);
        var first = Draft(store, repository); Assert(store.Create(first).Identifier == first.Identifier && store.Tasks().Count == 1, "Repeated request duplicated.");
        var second = Draft(store, repository); second = store.Amend(second with { Dependencies = [new(first.Identifier, first.Revision)] }, second.RecordVersion);
        await ExpectFailureAsync(() => Task.Run(() => store.Amend(first with { Dependencies = [new(second.Identifier, second.Revision)] }, first.RecordVersion)), "Cycle accepted.");
        await ExpectFailureAsync(() => Task.Run(() => store.Amend(first with { Dependencies = [new(first.Identifier, first.Revision)] }, first.RecordVersion)), "Self edge accepted.");
        await ExpectFailureAsync(() => Task.Run(() => store.Amend(first with { Dependencies = [new("missing", 1)] }, first.RecordVersion)), "Missing dependency accepted.");
        var cross = Draft(store, repository with { CommonDirectory = Path.Combine(_root, "other_common") });
        await ExpectFailureAsync(() => Task.Run(() => store.Amend(first with { Dependencies = [new(cross.Identifier, 1)] }, first.RecordVersion)), "Cross repository accepted.");
        second = store.Submit(second.Identifier, second.RecordVersion);
        var amended = store.Amend(first with { Title = "New revision" }, first.RecordVersion);
        await ExpectFailureAsync(() => Task.Run(() => store.Amend(first, first.RecordVersion)), "Stale edit overwrote revision.");
        var agent = Draft(store, repository, "implementation"); store.Submit(agent.Identifier, agent.RecordVersion);
        using (var connection = new SqliteConnection("Data Source=" + store.DatabasePath + ";Pooling=False"))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "UPDATE tasks SET body=$body WHERE identifier=$identifier";
            command.Parameters.AddWithValue("$body", JsonSerializer.Serialize(cross with { Kind = "future_adapter", State = "QUEUED" })); command.Parameters.AddWithValue("$identifier", cross.Identifier); command.ExecuteNonQuery();
        }
        runner.Resume();
        Assert(store.Eligibility().Single(row => row.Task.Identifier == second.Identifier).Reason.Contains("Waiting for task"), "Stale predecessor silently consumed.");
        Assert(store.Eligibility().Single(row => row.Task.Identifier == agent.Identifier).Reason.Contains("adapter") && store.Attempts(agent.Identifier).Count == 0, "Absent agent adapter reached dispatch.");
        Assert(store.Eligibility().Single(row => row.Task.Identifier == cross.Identifier).Reason.Contains("Unsupported task kind") && store.Attempts(cross.Identifier).Count == 0, "Unknown stored executor reached dispatch.");
        runner.Pause();
        var reopened = new QueueStore(Path.GetDirectoryName(store.DatabasePath)!); reopened.StartupHold();
        Assert(reopened.Tasks().Count == 4 && reopened.Control("paused") == "true" && reopened.History().Count > 5 && reopened.Task(amended.Identifier).Revision == 2, "Restart lost records/history/pause.");
        Assert(reopened.Task(first.Identifier).Dependencies?.Length == 0, "Failed graph edit partially changed graph.");
        var secret = first with { Identifier = "secret", RequestIdentifier = "secret", Instructions = "Authorization: Bearer should_not_persist", State = "DRAFT" };
        await ExpectFailureAsync(() => Task.Run(() => store.Create(secret)), "Secret task content persisted.");
    }

    /// <summary>Waits for an observed database predicate with a bounded deadline, never a fixed race-only sleep.</summary>
    private static async Task UntilAsync(Func<bool> predicate, string message, int seconds = 40)
    {
        var clock = Stopwatch.StartNew(); while (!predicate()) { if (clock.Elapsed.TotalSeconds > seconds) throw new InvalidOperationException(message); await Task.Delay(40); }
    }

    /// <summary>Verifies the real built-ins, truthful distinct outcomes and the shared global/repository writer gate.</summary>
    private static async Task QueueBuiltInsAsync()
    {
        var root = await RepositoryAsync("queue_builtins"); var services = QueueServices("builtins"); using var runner = services.Runner; var store = services.Store;
        var repository = await services.Operations.IdentityAsync(root, new(), default);
        var preservedPaths = new[] { "tracked.txt", "rename.txt", ".git/index", ".git/config", ".git/HEAD" };
        var before = preservedPaths.ToDictionary(path => path, path => File.ReadAllBytes(Path.Combine(root, path)));
        var cancelled = Draft(store, repository); store.Submit(cancelled.Identifier, cancelled.RecordVersion); runner.Cancel(cancelled.Identifier);
        var dependent = Draft(store, repository);
        dependent = store.Amend(dependent with { Dependencies = [new(cancelled.Identifier, cancelled.Revision)] }, dependent.RecordVersion);
        store.Submit(dependent.Identifier, dependent.RecordVersion);
        var inspect = Draft(store, repository); store.Submit(inspect.Identifier, inspect.RecordVersion);
        var prepare = Draft(store, repository, "prepare_worktree");
        prepare = store.Amend(prepare with { Target = "queue/task", Dependencies = [new(inspect.Identifier, inspect.Revision)] }, prepare.RecordVersion);
        var destination = Path.Combine(_root, "queue_workspace");
        var plan = await services.Operations.PlanAsync(repository, new(), "worktree", [], prepare.Target, "HEAD", destination, prepare.Identifier, default);
        prepare = store.Approve(prepare.Identifier, prepare.RecordVersion, plan); prepare = store.Submit(prepare.Identifier, prepare.RecordVersion);
        Assert(!Directory.Exists(destination) && store.Attempts().Count == 0, "Submit created workspace or attempt.");
        runner.Resume(); for (var index = 0; index < 10; index++) runner.Wake();
        await UntilAsync(() => store.Task(prepare.Identifier).State == "SUCCEEDED", "Built-ins failed: " + runner.Failure);
        runner.Pause();
        Assert(store.Attempts(inspect.Identifier).Count == 1 && store.Attempts(prepare.Identifier).Count == 1 && store.Task(cancelled.Identifier).State == "CANCELLED", "Duplicate wake or cancellation failed.");
        Assert(store.Attempts(dependent.Identifier).Count == 0 && store.Task(cancelled.Identifier).State == "CANCELLED", "Cancelled predecessor satisfied dependency.");
        Assert(before.All(pair => pair.Value.SequenceEqual(File.ReadAllBytes(Path.Combine(root, pair.Key)))) && (await GitAsync(destination, "rev-parse", "HEAD")).Trim() == plan.BaseCommit, "Preparation changed primary or base.");
        Assert(store.Task(prepare.Identifier).Validation == "Not run" && store.Task(prepare.Identifier).Stage.StartsWith("Workspace prepared"), "Preparation claimed implementation/validation.");
        Assert(store.Attempts(prepare.Identifier)[0].ConsumedDependencies?.Single().Revision == inspect.Revision, "Consumed revision missing.");
        var linked = await services.Operations.IdentityAsync(destination, new(), default);
        using (services.Journal.Acquire(repository)) await ExpectFailureAsync(() => Task.Run(() => new OperationJournal(services.Journal.CoordinatorDirectory).Acquire(linked).Dispose()), "Linked manual writer overlapped.");
        var another = Draft(store, repository); store.Submit(another.Identifier, another.RecordVersion);
        runner.Wake(); await Task.Delay(100); Assert(store.Attempts(another.Identifier).Count == 0, "Dispatch slipped after pause acknowledgement.");
        runner.Cancel(another.Identifier); await runner.StopAsync(false);
        File.WriteAllText(Path.Combine(repository.GitDirectory, "index.lock"), "fixture lock");
        var blockedPlan = plan with { Identifier = Guid.NewGuid().ToString("N"), Argument = "new-branch", Destination = Path.Combine(_root, "blocked_workspace") };
        await ExpectFailureAsync(() => services.Operations.ExecuteAsync(blockedPlan, new(), blockedPlan.TrustFingerprint, default), "Git lock ignored.");
        Assert(File.Exists(Path.Combine(repository.GitDirectory, "index.lock")), "Git lock deleted.");
    }

    /// <summary>Runs the actual queue runner in a helper process, pausing at internal test-only durability boundaries.</summary>
    private static async Task<int> QueueWorker(string[] arguments)
    {
        var store = new QueueStore(arguments[1]); var log = new DiagnosticLog(Path.Combine(arguments[1], "logs")); var git = new GitClient(log, arguments[5]);
        var journal = new OperationJournal(arguments[2]); var operations = new RepositoryOperations(git, log, journal);
        using var runner = new QueueRunner(store, git, operations, journal, new(), log);
        QueueRunner.TestBoundary = boundary => { if (boundary != arguments[4]) return; File.WriteAllText(arguments[3], boundary); Console.In.ReadLine(); };
        runner.Resume(); await Task.Delay(TimeSpan.FromMinutes(2)); return 9;
    }

    /// <summary>Starts only a controlled fixture helper with redirected input and no console window.</summary>
    private static Process StartQueueWorker(string state, string coordinator, string signal, string boundary)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var value in new[] { "--queue-worker", state, coordinator, signal, boundary, _root }) start.ArgumentList.Add(value);
        return Process.Start(start)!;
    }

    /// <summary>Kills actual test workers before launch/after effect and verifies restart reconciliation never duplicates Git effects.</summary>
    private static async Task QueueCrashesAsync()
    {
        foreach (var boundary in new[] { "before_dispatch", "after_effect", "after_edit" })
        {
            var root = await RepositoryAsync("crash_" + boundary); var services = QueueServices(boundary); services.Runner.Dispose();
            var repository = await services.Operations.IdentityAsync(root, new(), default);
            var task = Draft(services.Store, repository, "prepare_worktree"); var destination = Path.Combine(_root, "work_" + boundary);
            task = services.Store.Amend(task with { Target = "task_" + boundary }, task.RecordVersion);
            var plan = await services.Operations.PlanAsync(repository, new(), "worktree", [], "task_" + boundary, "HEAD", destination, task.Identifier, default);
            task = services.Store.Approve(task.Identifier, task.RecordVersion, plan); services.Store.Submit(task.Identifier, task.RecordVersion);
            var signal = Path.Combine(_root, boundary + ".signal");
            using var process = StartQueueWorker(Path.GetDirectoryName(services.Store.DatabasePath)!, services.Journal.CoordinatorDirectory, signal, boundary == "after_edit" ? "after_effect" : boundary);
            await UntilAsync(() => File.Exists(signal) || process.HasExited, "Crash worker failed to reach barrier.");
            if (process.HasExited) throw new InvalidOperationException("Crash worker exited: " + await process.StandardError.ReadToEndAsync());
            if (boundary == "after_edit") File.WriteAllText(Path.Combine(destination, "tracked.txt"), "Unfinished external edit; preserve me");
            await ExpectFailureAsync(() => Task.Run(() => services.Journal.AcquireRunner().Dispose()), "Second process acquired live runner.");
            var alternate = new QueueStore(Path.Combine(_root, "alternate_" + boundary));
            using (var alternative = new QueueRunner(alternate, Client("alternate"), services.Operations, services.Journal, new(), new DiagnosticLog(Path.Combine(_root, "alternative_log"))))
                await ExpectFailureAsync(() => Task.Run(alternative.Resume), "Alternate store bypassed live owner.");
            process.Kill(entireProcessTree: true); await process.WaitForExitAsync();
            var restartedLog = new DiagnosticLog(Path.Combine(_root, "restart_" + boundary));
            using var restarted = new QueueRunner(services.Store, new GitClient(restartedLog, _root), services.Operations, services.Journal, new(), restartedLog);
            if (boundary == "after_edit")
            {
                await ExpectFailureAsync(restarted.ReconcileAsync, "Changed worktree was automatically adopted as success.");
                Assert(services.Store.Task(task.Identifier).State == "BLOCKED" && services.Journal.Pending() is not null && File.ReadAllText(Path.Combine(destination, "tracked.txt")) == "Unfinished external edit; preserve me", "Unknown edited outcome lost barrier or files.");
                await ExpectFailureAsync(() => Task.Run(restarted.Resume), "Resume cleared recovery barrier.");
                continue;
            }
            await restarted.ReconcileAsync();
            var state = services.Store.Task(task.Identifier).State;
            Assert(state == (boundary == "before_dispatch" ? "FAILED" : "SUCCEEDED"), "Crash classified incorrectly: " + state);
            Assert(services.Store.Attempts(task.Identifier).Count == 1 && services.Journal.Pending() is null && services.Store.Control("startup_hold") == "true", "Recovery replayed or resumed.");
            await restarted.ReconcileAsync();
            if (boundary == "after_effect")
            {
                Assert(Directory.Exists(destination) && (await GitAsync(root, "worktree", "list", "--porcelain")).Split("branch refs/heads/task_after_effect").Length == 2, "Effect missing or duplicated.");
                await ExpectFailureAsync(() => Task.Run(() => services.Store.Retry(task.Identifier)), "Recovered success became retryable.");
                var attempt = services.Store.Attempts(task.Identifier).Single();
                await ExpectFailureAsync(() => Task.Run(() => services.Store.Finish(attempt, "FAILED", "late callback", "")), "Late callback changed terminal result.");
            }
            else Assert(!Directory.Exists(destination), "Before-dispatch crash produced effect.");
        }
    }

    /// <summary>Proves inherited descendants remain in the owned job after parent exit and unrelated helpers survive.</summary>
    private static async Task QueueChildrenAsync()
    {
        var unrelatedSignal = Path.Combine(_root, "unrelated.pid"); var childSignal = Path.Combine(_root, "owned.pid");
        var unrelatedStart = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
        unrelatedStart.ArgumentList.Add("--owned-child"); unrelatedStart.ArgumentList.Add(unrelatedSignal);
        using var unrelated = Process.Start(unrelatedStart)!;
        try
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { WorkingDirectory = _root };
            start.ArgumentList.Add("--orphan-parent"); start.ArgumentList.Add(childSignal);
            using var owned = new OwnedChildProcess(start); owned.Start();
            await owned.WaitForExitAsync(default); await UntilAsync(() => File.Exists(childSignal), "Owned descendant never started.");
            Assert(!OwnedChildProcess.IsStopped(owned.Evidence), "Parent exit incorrectly proved child exit.");
            Assert(!OwnedChildProcess.IsStopped(owned.Evidence with { ProcessIdentifier = unrelated.Id, ProcessStartTicks = 0 }), "PID substitution bypassed named-job ownership.");
            await ExpectFailureAsync(() => Task.Run(() => OwnedChildProcess.IsStopped(owned.Evidence with { SessionIdentifier = -1 })), "Unknown Windows session was inferred stopped.");
            await owned.ConfirmStoppedAsync(true);
            Assert(OwnedChildProcess.IsStopped(owned.Evidence) && !unrelated.HasExited, "Job cancellation failed or killed unrelated child.");
        }
        finally { unrelated.Kill(entireProcessTree: true); await unrelated.WaitForExitAsync(); }
        var coordinator = new OperationJournal(Path.Combine(_root, "manual_process_coord"));
        var repository = new RepositoryIdentity(_root, Path.Combine(_root, "manual_common"), Path.Combine(_root, "manual_common"));
        var plan = new GitOperationPlan(Guid.NewGuid().ToString("N"), "worktree", repository, "fixture", null, "", "", "", [], "", "", "", "", "Fixture manual process capacity");
        await coordinator.SaveAsync(new(1, plan, "INTENT", "Fixture process launched under a manual operation"));
        var manualStart = new ProcessStartInfo(Environment.ProcessPath!) { WorkingDirectory = _root }; manualStart.ArgumentList.Add("--owned-child"); manualStart.ArgumentList.Add(Path.Combine(_root, "manual_child.pid"));
        using var manualChild = new OwnedChildProcess(manualStart);
        using (coordinator.Acquire(repository)) using (coordinator.ObserveOwnedProcesses(plan)) manualChild.Start();
        var otherRepository = repository with { CommonDirectory = Path.Combine(_root, "another_common") };
        await ExpectFailureAsync(() => Task.Run(() => coordinator.Acquire(otherRepository).Dispose()), "Manual descendant released global capacity for another repository.");
        await manualChild.ConfirmStoppedAsync(true);
        using (coordinator.Acquire(otherRepository)) Assert(coordinator.Read(repository).Single().State == "INTENT", "Stopped-process capacity release erased unresolved intent.");
        var exitServices = QueueServices("unresolved_exit"); using var exitRunner = exitServices.Runner;
        var exitTask = Draft(exitServices.Store, repository); exitTask = exitServices.Store.Submit(exitTask.Identifier, exitTask.RecordVersion);
        var generation = exitServices.Store.Own("fixture_owner", true);
        var exitAttempt = exitServices.Store.Claim(exitTask.Identifier, exitTask.RecordVersion, "fixture_owner", generation)!;
        using var exitChild = new OwnedChildProcess(manualStart); exitChild.Start();
        exitServices.Store.ProcessStarted(exitAttempt, exitChild.Evidence);
        await exitServices.Journal.PendingAsync(new(exitServices.Store.DatabasePath, exitAttempt.Identifier, "fixture_owner", generation));
        await ExpectFailureAsync(() => exitRunner.StopAsync(false), "Wait-and-exit claimed success while a recovered owned child was still active.");
        Assert(exitServices.Store.Active() is not null && !OwnedChildProcess.IsStopped(exitChild.Evidence), "Unresolved exit released active capacity.");
        await exitChild.ConfirmStoppedAsync(true); exitServices.Store.Cancel(exitTask.Identifier);
        exitServices.Store.Finish(exitAttempt, "CANCELLED", "Fixture child proved stopped", "No repository mutation"); exitServices.Journal.ClearPending(exitAttempt.Identifier);
        await exitRunner.StopAsync(false);
    }

    /// <summary>Synchronises pause/cancel at real executor boundaries and preserves a completed effect's actual outcome.</summary>
    private static async Task QueueControlRacesAsync()
    {
        foreach (var afterCompletion in new[] { false, true })
        {
            var name = afterCompletion ? "late_cancel" : "active_cancel";
            var root = await RepositoryAsync(name); var services = QueueServices(name); using var runner = services.Runner;
            var repository = await services.Operations.IdentityAsync(root, new(), default);
            var task = Draft(services.Store, repository); services.Store.Submit(task.Identifier, task.RecordVersion);
            var next = Draft(services.Store, repository); services.Store.Submit(next.Identifier, next.RecordVersion);
            using var reached = new ManualResetEventSlim(); using var release = new ManualResetEventSlim();
            QueueRunner.TestBoundary = boundary => { if (boundary == (afterCompletion ? "after_inspection" : "before_dispatch")) { reached.Set(); release.Wait(TimeSpan.FromSeconds(30)); } };
            try
            {
                runner.Resume(); await UntilAsync(() => reached.IsSet, "Control barrier not reached.");
                runner.Pause(); runner.Cancel(task.Identifier);
                Assert(services.Store.Task(task.Identifier).State == "CANCEL_REQUESTED", "Active cancellation prematurely became terminal.");
                release.Set();
                await UntilAsync(() => services.Store.Active() is null, "Cancellation/reconciliation did not finish.");
                Assert(services.Store.Task(task.Identifier).State == (afterCompletion ? "SUCCEEDED" : "CANCELLED"), "Cancellation race lost actual outcome.");
                if (afterCompletion) Assert(services.Store.Task(task.Identifier).Reason.Contains("Cancellation arrived after completion"), "Late-cancellation explanation missing.");
                Assert(services.Store.Attempts(next.Identifier).Count == 0 && services.Store.Control("paused") == "true", "Pause let a later task slip through.");
                await runner.StopAsync(false);
            }
            finally { release.Set(); QueueRunner.TestBoundary = null; }
        }
    }

    /// <summary>Cancels an actually running contained fixture command and bounds automatic retry to classified read-only timeouts.</summary>
    private static async Task QueueProcessCancellationAsync()
    {
        var root = await RepositoryAsync("queue_cancel_process"); var identity = await Services("cancel_identity").Operations.IdentityAsync(root, new(), default);
        foreach (var timeout in new[] { false, true })
        {
            var name = timeout ? "read_timeout" : "read_cancel"; var signal = Path.Combine(_root, name + ".signal");
            Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_FORWARD_GIT", "queue_delay|" + signal);
            var services = QueueServices(name, new() { GitExecutable = Environment.ProcessPath!, OperationTimeoutSeconds = 5 }); using var runner = services.Runner;
            try
            {
                var task = Draft(services.Store, identity); services.Store.Submit(task.Identifier, task.RecordVersion); runner.Resume();
                await UntilAsync(() => File.Exists(signal), "Owned delayed read never launched.");
                if (!timeout) runner.Cancel(task.Identifier);
                await UntilAsync(() => services.Store.Task(task.Identifier).State == (timeout ? "FAILED" : "CANCELLED") && services.Store.Active() is null && (!timeout || services.Store.Attempts(task.Identifier).Count == 3), "Read cancellation/retry outcome failed: " + runner.Failure, 65);
                runner.Pause(); Assert(services.Store.Attempts(task.Identifier).Count == (timeout ? 3 : 1), "Read retry exceeded cap or cancellation retried.");
                Assert(services.Store.Attempts(task.Identifier).SelectMany(attempt => services.Store.Processes(attempt.Identifier)).All(OwnedChildProcess.IsStopped), "Capacity released before owned process exit.");
                if (timeout)
                {
                    var dependent = Draft(services.Store, identity); dependent = services.Store.Amend(dependent with { Dependencies = [new(task.Identifier, task.Revision)] }, dependent.RecordVersion); services.Store.Submit(dependent.Identifier, dependent.RecordVersion);
                    var independent = Draft(services.Store, identity); services.Store.Submit(independent.Identifier, independent.RecordVersion);
                    runner.UpdatePreferences(new()); runner.Resume();
                    await UntilAsync(() => services.Store.Task(independent.Identifier).State == "SUCCEEDED", "Independent work was starved by failed predecessor.");
                    runner.Pause(); Assert(services.Store.Attempts(dependent.Identifier).Count == 0, "Failed predecessor satisfied dependency.");
                }
                await runner.StopAsync(false);
            }
            finally { Environment.SetEnvironmentVariable("GITFLOW_ACCEPTANCE_FORWARD_GIT", null); }
        }
    }

    /// <summary>Exercises real SQLite contention, full/denied storage, unknown schema preservation and native backup/upgrade/restore.</summary>
    private static async Task QueueStorageAsync()
    {
        var root = await RepositoryAsync("storage_queue"); var services = QueueServices("storage"); using var runner = services.Runner;
        var repository = await services.Operations.IdentityAsync(root, new(), default); var task = Draft(services.Store, repository);
        var directory = Path.GetDirectoryName(services.Store.DatabasePath)!;
        var backup = Path.Combine(_root, "queue.backup"); services.Store.Backup(backup);
        var restored = QueueStore.RestoreCopy(backup, Path.Combine(_root, "restored"));
        Assert(JsonSerializer.Serialize(restored.Task(task.Identifier)) == JsonSerializer.Serialize(task) && restored.Control("startup_hold") == "true", "Restore lost identity or recovery hold.");
        using (var connection = new SqliteConnection("Data Source=" + restored.DatabasePath + ";Pooling=False"))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "DROP TABLE repository_controls; PRAGMA user_version=1"; command.ExecuteNonQuery();
        }
        var upgraded = new QueueStore(Path.GetDirectoryName(restored.DatabasePath)!, services.Journal);
        Assert(upgraded.Task(task.Identifier).Identifier == task.Identifier && Directory.GetFiles(Path.GetDirectoryName(restored.DatabasePath)!, "*.backup").Length == 1, "Upgrade backup/identity missing.");
        using (var connection = new SqliteConnection("Data Source=" + services.Store.DatabasePath + ";Pooling=False"))
        {
            connection.Open(); using var transaction = connection.BeginTransaction(); using var command = connection.CreateCommand(); command.Transaction = transaction; command.CommandText = "UPDATE controls SET value=value WHERE name='paused'"; command.ExecuteNonQuery();
            await ExpectFailureAsync(() => Task.Run(() => Draft(services.Store, repository)), "Busy store falsely saved draft."); transaction.Rollback();
            command.Transaction = null; command.CommandText = "PRAGMA page_count"; var pages = Convert.ToInt32(command.ExecuteScalar()); command.CommandText = "PRAGMA max_page_count=" + pages; command.ExecuteScalar();
            services.Store.TestMaximumPages = pages;
            await ExpectFailureAsync(() => Task.Run(() => { for (var index = 0; index < 100; index++) services.Store.Create(new(Guid.NewGuid().ToString("N"), Guid.NewGuid().ToString("N"), "inspect", "Full fixture", new string('x', 30000), "", repository)); }), "Disk-full SQLite fixture never failed.");
            command.CommandText = "PRAGMA max_page_count=2147483646"; command.ExecuteScalar();
            services.Store.TestMaximumPages = null;
        }
        var futureDirectory = Path.Combine(_root, "future_queue"); var future = QueueStore.RestoreCopy(backup, futureDirectory);
        using (var connection = new SqliteConnection("Data Source=" + future.DatabasePath + ";Pooling=False")) { connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version=99"; command.ExecuteNonQuery(); }
        var bytes = File.ReadAllBytes(future.DatabasePath);
        await ExpectFailureAsync(() => Task.Run(() => new QueueStore(futureDirectory)), "Future schema accepted."); Assert(bytes.SequenceEqual(File.ReadAllBytes(future.DatabasePath)), "Future schema changed.");
        var corruptDirectory = Path.Combine(_root, "corrupt_queue"); Directory.CreateDirectory(corruptDirectory); File.WriteAllText(Path.Combine(corruptDirectory, "queue.sqlite3"), "preserve-corrupt");
        await ExpectFailureAsync(() => Task.Run(() => new QueueStore(corruptDirectory)), "Corrupt store reset.");
        Assert(File.ReadAllText(Path.Combine(corruptDirectory, "queue.sqlite3")) == "preserve-corrupt", "Corrupt evidence lost.");
        using (new FileStream(services.Store.DatabasePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) await ExpectFailureAsync(() => Task.Run(() => services.Store.Pause(false)), "Denied store acknowledged resume.");
    }

    /// <summary>Uses discovered legacy request fields on isolated copies and proves repeat/no-cutover/source-change boundaries.</summary>
    private static async Task QueueMigrationAsync()
    {
        var directory = Path.Combine(_root, "legacy_export"); Directory.CreateDirectory(directory);
        var identifier = "request_" + new string('a', 40); var other = "request_" + new string('b', 40);
        var firstPath = Path.Combine(directory, "first.json");
        await File.WriteAllTextAsync(firstPath, JsonSerializer.Serialize(new { schema = 1, id = identifier, source = new string('a', 40), @base = new string('c', 40), title = "Same title", summary = "Inert <script>text</script>", size = "patch", dependencies = Array.Empty<string>(), submitted_utc = "2026-11-13", state = "integrated", attempts = new[] { new { candidate = "legacy evidence" } } }));
        await File.WriteAllTextAsync(Path.Combine(directory, "second.json"), JsonSerializer.Serialize(new { schema = 1, id = other, source = new string('b', 40), @base = new string('c', 40), title = "Same title", summary = "second", size = "patch", dependencies = new[] { identifier }, state = "queued", attempts = Array.Empty<string>() }));
        var before = File.ReadAllBytes(firstPath); var preview = MigrationPreview.Read(directory); var repeated = MigrationPreview.Read(directory);
        Assert(preview.SnapshotIdentity == repeated.SnapshotIdentity && preview.Records[0].Attempts == 1, "Preview unstable/lost attempts.");
        var fixture = new RepositoryIdentity(Path.Combine(_root, "migration_fixture"), Path.Combine(_root, "migration_fixture", ".git"), Path.Combine(_root, "migration_fixture", ".git"));
        var staging = Path.Combine(_root, "migration_stage");
        var identityFile = Path.Combine(_root, "migration_identity.json"); File.WriteAllText(identityFile, JsonSerializer.Serialize(fixture));
        var signal = Path.Combine(_root, "migration_committed.signal");
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true };
        foreach (var argument in new[] { "--migration-worker", directory, staging, identityFile, signal, Path.Combine(_root, "active", "queue.sqlite3") }) start.ArgumentList.Add(argument);
        using (var worker = Process.Start(start)!)
        {
            await UntilAsync(() => File.Exists(signal) || worker.HasExited, "Migration worker did not reach a committed draft.");
            if (worker.HasExited) throw new InvalidOperationException("Migration worker failed: " + await worker.StandardError.ReadToEndAsync());
            worker.Kill(entireProcessTree: true); await worker.WaitForExitAsync();
        }
        var converted = MigrationPreview.Rehearse(preview, staging, fixture, Path.Combine(_root, "active", "queue.sqlite3"));
        MigrationPreview.Rehearse(preview, staging, fixture, Path.Combine(_root, "active", "queue.sqlite3"));
        Assert(converted.Tasks().Count == 2 && converted.Tasks().All(task => task.State == "DRAFT" && task.Kind == "implementation") && converted.Attempts().Count == 0 && before.SequenceEqual(File.ReadAllBytes(firstPath)), "Rehearsal duplicated/activated tasks or changed source.");
        await File.AppendAllTextAsync(firstPath, "\n"); await ExpectFailureAsync(() => Task.Run(() => MigrationPreview.VerifyUnchanged(preview)), "Changed source preview remained valid.");
        var unknown = File.ReadAllText(firstPath).Replace("integrated", "mystery"); File.WriteAllText(firstPath, unknown);
        Assert(MigrationPreview.Read(directory).Records.Any(record => record.Blockers.Any(blocker => blocker.Contains("Unknown state"))), "Unknown state guessed success.");
        File.WriteAllText(firstPath, unknown.Replace("\"size\":\"patch\"", "\"token\":\"must_not_appear\",\"size\":\"patch\""));
        Assert(!JsonSerializer.Serialize(MigrationPreview.Read(directory)).Contains("must_not_appear", StringComparison.Ordinal), "Secret field leaked into preview.");
    }

    /// <summary>Proves database uniqueness beyond the UI, post-effect persistence barriers and bounded large-history reads.</summary>
    private static async Task QueueAdditionalBoundariesAsync()
    {
        var root = await RepositoryAsync("additional_queue"); var services = QueueServices("additional");
        var repository = await services.Operations.IdentityAsync(root, new(), default);
        var duplicate = new QueueTask("same_request", "same_request", "inspect", "Repeated request", "", "", repository);
        var requestFile = Path.Combine(_root, "submission.json"); File.WriteAllText(requestFile, JsonSerializer.Serialize(duplicate));
        Process SubmitProcess()
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            foreach (var argument in new[] { "--queue-submit", Path.GetDirectoryName(services.Store.DatabasePath)!, requestFile }) start.ArgumentList.Add(argument);
            return Process.Start(start)!;
        }
        using (var first = SubmitProcess()) using (var second = SubmitProcess())
        {
            await Task.WhenAll(first.WaitForExitAsync(), second.WaitForExitAsync());
            Assert(first.ExitCode == 0 && second.ExitCode == 0 && services.Store.Tasks().Count == 1, "Cross-process request deduplication failed: " + await first.StandardError.ReadToEndAsync() + await second.StandardError.ReadToEndAsync());
        }
        var task = Draft(services.Store, repository, "prepare_worktree");
        task = services.Store.Amend(task with { Target = "result_failure" }, task.RecordVersion);
        var destination = Path.Combine(_root, "result_failure_workspace");
        var plan = await services.Operations.PlanAsync(repository, new(), "worktree", [], "result_failure", "HEAD", destination, task.Identifier, default);
        task = services.Store.Approve(task.Identifier, task.RecordVersion, plan); services.Store.Submit(task.Identifier, task.RecordVersion);
        FileStream? denial = null; using var reached = new ManualResetEventSlim();
        QueueRunner.TestBoundary = boundary => { if (boundary == "after_effect") { denial = new FileStream(services.Store.DatabasePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None); reached.Set(); } };
        try
        {
            services.Runner.Resume(); await UntilAsync(() => reached.IsSet, "Post-effect persistence barrier not reached.");
            await UntilAsync(() => services.Runner.Failure.Length > 0, "Result-store failure not surfaced.");
            await services.Runner.Completion.WaitAsync(TimeSpan.FromSeconds(15));
            Assert(services.Journal.Pending() is not null && Directory.Exists(destination), "Result failure lost durable barrier/effect.");
        }
        finally { denial?.Dispose(); QueueRunner.TestBoundary = null; services.Runner.Dispose(); }
        await Task.Delay(100);
        var log = new DiagnosticLog(Path.Combine(_root, "result_restart"));
        using var restart = new QueueRunner(services.Store, new GitClient(log, _root), services.Operations, services.Journal, new(), log);
        await restart.ReconcileAsync(); Assert(services.Store.Task(task.Identifier).State == "SUCCEEDED" && services.Store.Attempts(task.Identifier).Count == 1, "Post-effect result failure replayed or lost effect.");
        var clock = Stopwatch.StartNew(); for (var index = 0; index < 1000; index++) Draft(services.Store, repository);
        var saveMilliseconds = clock.ElapsedMilliseconds; clock.Restart();
        var rows = services.Store.Eligibility(); var history = services.Store.History(limit: 100);
        Console.WriteLine($"Queue fixture: {rows.Count} tasks, SQLite {services.Store.EngineVersion}, durable save {saveMilliseconds} ms, eligibility/history {clock.ElapsedMilliseconds} ms, history page {history.Count}.");
        Assert(rows.Count == 1002 && history.Count == 100, "Large history was not bounded or tasks lost.");
    }

    /// <summary>Shows explicit admission blockers and permits independent read-only work without executing unqualified helpers.</summary>
    private static async Task QueueAdmissionGatesAsync()
    {
        foreach (var mode in new[] { "manual_busy", "legacy", "hook" })
        {
            var root = await RepositoryAsync("gate_" + mode); var services = QueueServices("gate_" + mode); using var runner = services.Runner;
            var repository = await services.Operations.IdentityAsync(root, new(), default);
            var task = Draft(services.Store, repository, "prepare_worktree"); task = services.Store.Amend(task with { Target = "gate_task" }, task.RecordVersion);
            var destination = Path.Combine(_root, "gate_work_" + mode);
            var plan = await services.Operations.PlanAsync(repository, new(), "worktree", [], task.Target, "HEAD", destination, task.Identifier, default);
            task = services.Store.Approve(task.Identifier, task.RecordVersion, plan); services.Store.Submit(task.Identifier, task.RecordVersion);
            IDisposable? manual = null;
            if (mode == "manual_busy") manual = services.Journal.Acquire(repository);
            else if (mode == "legacy") { Directory.CreateDirectory(Path.Combine(repository.CommonDirectory, "gameforge_queue")); File.WriteAllText(Path.Combine(repository.CommonDirectory, "gameforge_queue", "configuration.json"), "legacy fixture reservation"); }
            else File.WriteAllText(Path.Combine(repository.CommonDirectory, "hooks", "post-checkout"), "#!/bin/sh\necho should_never_run > forbidden.txt\n");
            var independent = Draft(services.Store, repository); services.Store.Submit(independent.Identifier, independent.RecordVersion);
            try
            {
                runner.Resume(); await UntilAsync(() => services.Store.Task(task.Identifier).State == "BLOCKED" && services.Store.Task(independent.Identifier).State == "SUCCEEDED", "Admission gate or independent progress failed: " + runner.Failure);
                runner.Pause(); Assert(!Directory.Exists(destination) && !File.Exists(Path.Combine(root, "forbidden.txt")) && services.Store.Attempts(task.Identifier).Count == 0, "Admission blocker allowed workspace/helper dispatch.");
                Assert(services.Store.Task(task.Identifier).Reason.Length > 0, "Unexplained blocked task.");
                await runner.StopAsync(false);
            }
            finally { manual?.Dispose(); }
        }
    }
}
