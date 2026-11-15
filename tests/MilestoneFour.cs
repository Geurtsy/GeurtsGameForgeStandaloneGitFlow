// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using GeurtsGameForge.GitFlow;
using Microsoft.Data.Sqlite;

/// <summary>Exercises the adapter using synthetic stdio helpers and disposable real Git worktrees, never a paid provider.</summary>
internal static partial class Program
{
    /// <summary>Lists focused protocol, lifecycle, isolation-gate, migration and non-inference local provider scenarios.</summary>
    private static IEnumerable<(string Name, Func<Task> Run)> MilestoneFourChecks() =>
    [
        ("M4 Bounded fragmented UTF8 RPC, malformed frames and private-stream exclusion", AppServerFramingAsync),
        ("M4 Account catalogue pagination, unavailable settings and fail-closed qualification", CodexStatusAsync),
        ("M4 One scoped turn, actual changes, awaiting review and dependency boundary", AgentCompletionAsync),
        ("M4 Durable one-use approvals, stale callbacks and separate explicit user input", AgentDecisionsAsync),
        ("M4 Cancellation, unknown requests, lost turn identity and recovery without replay", AgentFailuresAsync),
        ("M4 Real worker crash after turn reply, job recovery and no duplicate dispatch", AgentCrashAsync),
        ("M4 Native schema 2 backup migration and source-bound consent invalidation", AgentMigrationAsync),
        ("M4 Installed official executable non-inference handshake and sandbox readiness", InstalledCodexAsync)
        ,("M4 Completed same-attempt preparation, retained continuation, overrides and reservation", AgentLifecycleCompletionAsync)
        ,("M4 Interleaved pending requests, resolution, measured usage and uncertain interruption", AgentInterleavingAsync)
        ,("M4 Provider failure and unchanged completion retain actual evidence", AgentProviderOutcomesAsync)
    ];

    /// <summary>Builds a test-only protocol child; production adapter selection has no fake-provider option.</summary>
    private static ProcessStartInfo FixtureStart(string mode, string area = "")
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = _root };
        foreach (var argument in new[] { "--app-server-fixture", mode, area }) start.ArgumentList.Add(argument);
        return start;
    }

    /// <summary>Speaks a small deterministic synthetic protocol, including deliberate failure and human-decision boundaries.</summary>
    private static async Task<int> AppServerFixtureAsync(string[] arguments)
    {
        var mode = arguments[1]; var area = arguments[2]; var workspace = "";
        async Task Send(object value) { await Console.Out.WriteLineAsync(JsonSerializer.Serialize(value)); await Console.Out.FlushAsync(); }
        async Task Complete(string outcome)
        {
            await Send(new { method = "turn/completed", @params = new { threadId = "fixture-thread", turn = new { id = "fixture-turn", status = outcome } } });
        }
        while (await Console.In.ReadLineAsync() is { } line)
        {
            using var parsed = JsonDocument.Parse(line); var message = parsed.RootElement;
            if (!message.TryGetProperty("method", out var methodValue))
            {
                if (mode == "multiplex" && CodexAdapter.Text(message, "id") == "approval-2")
                {
                    await Send(new { method = "item/completed", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", item = new { type = "fileChange", id = "file-item", status = "completed", changes = new[] { new { path = Path.Combine(area, "result.txt"), kind = new { type = "add" } } } } } });
                    await Send(new { method = "thread/tokenUsage/updated", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", tokenUsage = new { total = new { inputTokens = 10, outputTokens = 5, totalTokens = 15 } } } });
                    await Complete("completed");
                }
                if (mode == "approval" && message.TryGetProperty("result", out var result) && result.TryGetProperty("decision", out var decision) && decision.GetString() == "accept") await File.WriteAllTextAsync(Path.Combine(area, "result.txt"), "Synthetic approved edit\n");
                if (mode == "input" && message.TryGetProperty("result", out var answer)) await File.WriteAllTextAsync(Path.Combine(area, "result.txt"), answer.GetRawText());
                if (area.Length > 0) await File.WriteAllTextAsync(Path.Combine(area, "rpc-reply.txt"), message.GetRawText());
                if (mode is "approval" or "input") await Complete("completed");
                continue;
            }
            var method = methodValue.GetString()!;
            if (method == "initialized") continue;
            var id = message.GetProperty("id").Clone(); var parameters = message.GetProperty("params");
            if (method == "initialize")
            {
                if (mode == "oversized") { await Console.Out.WriteAsync(new string('x', 1024 * 1024 + 1)); await Console.Out.FlushAsync(); continue; }
                if (mode == "malformed") { await Console.Out.WriteLineAsync("{broken}"); await Console.Out.FlushAsync(); continue; }
                await Send(new { id, result = new { userAgent = "synthetic-only" } });
            }
            else if (method == "test/fragment")
            {
                await Send(new { method = "item/reasoning/textDelta", @params = new { delta = "private-synthetic-reasoning" } });
                await Send(new { id = 99999, result = new { ignored = true } });
                var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { id, result = new { text = "héllo 🧱\nquoted" } }) + "\n");
                using var output = Console.OpenStandardOutput();
                foreach (var value in bytes) { output.WriteByte(value); output.Flush(); await Task.Delay(1); }
                await Console.Error.WriteAsync("synthetic-secret-part-one"); await Console.Error.FlushAsync(); await Console.Error.WriteAsync("-two");
            }
            else if (method == "test/orphan")
            {
                var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = area };
                child.ArgumentList.Add("--owned-child"); child.ArgumentList.Add(Path.Combine(area, "transport-descendant.pid")); Process.Start(child);
                await Send(new { id, result = new { started = true } });
            }
            else if (method == "account/read") await Send(new { id, result = new { account = mode == "signedout" ? null : new { type = "chatgpt", email = mode == "accountdrift" ? "changed@example.invalid" : "fixture@example.invalid", planType = "fixture" }, requiresOpenaiAuth = true } });
            else if (method == "account/login/start") await Send(new { id, result = new { type = "chatgptDeviceCode", verificationUrl = "https://auth.openai.com/device", userCode = "SYNTHETIC-CODE", loginId = "fixture-login" } });
            else if (method is "account/login/cancel" or "account/logout") await Send(new { id, result = new { } });
            else if (method == "windowsSandbox/readiness") await Send(new { id, result = new { status = "ready" } });
            else if (method == "configRequirements/read") await Send(new { id, result = new { requirements = (object?)null } });
            else if (method == "config/read") await Send(new { id, result = new { config = new { approvals_reviewer = "user", web_search = "disabled" }, layers = new[] { new { name = new { type = "sessionFlags" }, config = new { features = CodexAdapter.DisabledFeatures.ToDictionary(name => name, _ => false) }, disabledReason = (string?)null } }, origins = new { } } });
            else if (method == "skills/list") await Send(new { id, result = new { data = new[] { new { cwd = area, errors = Array.Empty<object>(), skills = Array.Empty<object>() } } } });
            else if (method == "plugin/installed") await Send(new { id, result = new { marketplaces = Array.Empty<object>(), marketplaceLoadErrors = Array.Empty<object>() } });
            else if (method == "mcpServerStatus/list") await Send(new { id, result = new { data = Array.Empty<object>(), nextCursor = (string?)null } });
            else if (method == "model/list")
            {
                var second = CodexAdapter.Text(parameters, "cursor") == "second";
                await Send(new { id, result = new { data = new[] { new { model = second ? "fixture-second" : "fixture-model", displayName = "Synthetic model", defaultReasoningEffort = "low", supportedReasoningEfforts = new[] { new { reasoningEffort = "low" } } } }, nextCursor = second ? null : "second" } });
            }
            else if (method is "thread/start" or "thread/resume")
            {
                workspace = parameters.GetProperty("cwd").GetString()!;
                await Send(new { id, result = new { thread = new { id = "fixture-thread" }, model = mode == "modeldrift" ? "wrong-model" : parameters.GetProperty("model").GetString(), modelProvider = "openai", approvalsReviewer = "user", approvalPolicy = "on-request", cwd = workspace, activePermissionProfile = new { id = "gitflow-task" }, runtimeWorkspaceRoots = new[] { workspace } } });
            }
            else if (method == "turn/start")
            {
                if (mode != "nochange") await File.AppendAllTextAsync(Path.Combine(area, "turn-sends.txt"), "one bounded synthetic turn\n");
                if (mode == "lost-turn") { await File.WriteAllTextAsync(Path.Combine(area, "result.txt"), "Synthetic effect before lost reply"); return 0; }
                await Send(new { id, result = new { turn = new { id = "fixture-turn", status = "inProgress" } } });
                if (mode == "provider-failed")
                {
                    await Send(new { method = "error", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", error = new { message = "Synthetic provider capacity unavailable; no fallback authorized" }, willRetry = false } });
                    await Complete("failed");
                }
                else if (mode == "nochange") await Complete("completed");
                else if (mode.StartsWith("approval", StringComparison.Ordinal) || mode == "multiplex")
                {
                    await Send(new { method = "item/started", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", item = new { type = "fileChange", id = "file-item", changes = new[] { new { path = Path.Combine(area, "result.txt"), kind = new { type = "add" } } } } } });
                    await Send(new { id = "approval-1", method = "item/fileChange/requestApproval", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "file-item", reason = "Synthetic in-scope patch" } });
                    if (mode == "multiplex")
                    {
                        await Send(new { id = "approval-2", method = "item/fileChange/requestApproval", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "file-item", reason = "Second synthetic request while first is pending" } });
                        await Send(new { method = "serverRequest/resolved", @params = new { threadId = "fixture-thread", requestId = "approval-1" } });
                    }
                }
                else if (mode == "input") await Send(new { id = "input-1", method = "item/tool/requestUserInput", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "input-item", questions = new[] { new { id = "detail", header = "Detail", question = "Choose a synthetic label" } } } });
                else if (mode == "unknown") await Send(new { id = "unknown-1", method = "item/permissions/requestApproval", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "unknown-item" } });
                else if (mode == "outside") { await File.WriteAllTextAsync(Path.Combine(workspace, "tracked.txt"), "Out of scope synthetic mutation"); await Complete("completed"); }
                else if (!mode.StartsWith("hold", StringComparison.Ordinal))
                {
                    await File.WriteAllTextAsync(Path.Combine(area, "result.txt"), "Synthetic actual edit\n");
                    await Send(new { method = "item/agentMessage/delta", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "message-1", delta = "sk-synthetic" } });
                    await Send(new { method = "item/agentMessage/delta", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", itemId = "message-1", delta = "01234567890123456789" } });
                    await Send(new { method = "item/completed", @params = new { threadId = "fixture-thread", turnId = "fixture-turn", item = new { type = "agentMessage", id = "message-1", text = "Synthetic public output: sk-synthetic01234567890123456789 <script>inert markup</script>" } } });
                    await Complete("completed");
                }
            }
            else if (method == "turn/interrupt") { await Send(new { id, result = new { } }); if (mode != "hold-no-terminal") await Complete("interrupted"); }
            else if (method == "thread/read") await Send(new { id, result = new { thread = new { id = "fixture-thread", turns = new[] { new { id = "fixture-turn", status = "completed" } } } } });
            else await Send(new { id, error = new { code = -32601, message = "Synthetic unsupported request" } });
        }
        return 0;
    }

    /// <summary>Exercises framing and bounded failures against actual owned child pipes.</summary>
    private static async Task AppServerFramingAsync()
    {
        await using (var transport = new AppServerTransport(FixtureStart("framing")))
        {
            await transport.RequestAsync("initialize", new { });
            var result = await transport.RequestAsync("test/fragment", new { });
            Assert(result.GetProperty("text").GetString() == "héllo 🧱\nquoted", "Fragmented Unicode RPC changed content.");
            Assert(!transport.Events.TryRead(out _), "Private reasoning leaked into the event channel.");
            await transport.StopAsync(); Assert(OwnedChildProcess.IsStopped(transport.ProcessEvidence), "Transport job still running.");
        }
        foreach (var mode in new[] { "malformed", "oversized" })
        {
            await using var transport = new AppServerTransport(FixtureStart(mode));
            await ExpectFailureAsync(() => transport.RequestAsync("initialize", new { }), "Unsafe frame was accepted.");
            Assert(transport.Failure.Length > 0 && !transport.Failure.Contains("synthetic-secret"), "Framing failure was unbounded or exposed raw stderr.");
        }
        await using (var transport = new AppServerTransport(FixtureStart("descendant", _root)))
        {
            await transport.RequestAsync("initialize", new { }); await transport.RequestAsync("test/orphan", new { });
            await UntilAsync(() => File.Exists(Path.Combine(_root, "transport-descendant.pid")), "Contained descendant never started.");
            await transport.StopAsync(); Assert(OwnedChildProcess.IsStopped(transport.ProcessEvidence), "Transport released capacity with a surviving descendant.");
            await ExpectFailureAsync(() => transport.RequestAsync("initialize", new { }), "Stopped connection accepted new requests.");
        }
    }

    /// <summary>Checks explicit metadata and distinguishes a model catalogue from authorization to spend usage.</summary>
    private static async Task CodexStatusAsync()
    {
        var adapter = new CodexAdapter(Path.Combine(_root, "status_profile")) { FixtureProcess = () => FixtureStart("status") };
        var settings = new CodexSettings(Environment.ProcessPath!, "fixture-model", "low");
        var status = await adapter.CheckAsync(settings);
        Assert(status.Models.Length == 2 && status.State == "AUTHENTICATED" && !status.AccountReference.Contains("@"), "Actual metadata pagination/account projection failed.");
        Assert(adapter.ExecutionBlocker(settings).Contains("not been qualified"), "Unqualified native isolation allowed a turn.");
        adapter.EvaluateNewContract = true;
        Assert(adapter.ExecutionBlocker(settings).Contains("production dispatch is disabled"), "Evaluation contract could reuse production qualification.");
        adapter.EvaluateNewContract = false;
        Assert(adapter.ExecutionBlocker(settings with { DefaultModel = "unavailable-saved-choice" }).Contains("unavailable"), "Unavailable model was silently substituted.");
        adapter.FixtureProcess = () => FixtureStart("signedout"); await adapter.CheckAsync(settings);
        Assert(adapter.ExecutionBlocker(settings).Contains("signed out"), "Signed-out status admitted a turn.");
        await ExpectFailureAsync(() => adapter.BeginLoginAsync(settings, false), "Unconfirmed profile authentication started.");
        await using (var login = await adapter.BeginLoginAsync(settings, true))
        {
            Assert(login.UserCode == "SYNTHETIC-CODE", "Device login did not preserve the ephemeral provider code.");
            await ExpectFailureAsync(() => adapter.CheckAsync(settings), "Authentication profile was not interlocked during device login.");
        }
        await ExpectFailureAsync(() => adapter.LogoutAsync(settings, false), "Unconfirmed profile logout started.");
        await adapter.LogoutAsync(settings, true); Assert(adapter.Connection is null, "Logout retained prior account authorization.");
    }

    /// <summary>Contains only fixture-owned services and their deliberately test-qualified synthetic adapter.</summary>
    private sealed record AgentFixture(QueueStore Store, QueueRunner Runner, CodexAdapter Adapter, AgentScope Scope, RepositoryOperations Operations, OperationJournal Journal, QueueTask Task, string Workspace, string Area);

    /// <summary>Prepares a disposable registered task worktree and approves a frozen synthetic task.</summary>
    private static async Task<AgentFixture> AgentServicesAsync(string name, string mode, bool prepare = false)
    {
        var source = await RepositoryAsync("agent_" + name);
        Directory.CreateDirectory(Path.Combine(source, "work")); await File.WriteAllTextAsync(Path.Combine(source, "work", "input.txt"), "Synthetic task input\n");
        await GitAsync(source, "add", "work/input.txt"); await GitAsync(source, "commit", "-m", "Synthetic task input");
        var workspace = Path.Combine(_root, "agent_wt_" + name); if (!prepare) await GitAsync(source, "worktree", "add", "-b", "codex/" + name, workspace);
        var directory = Path.Combine(_root, "agent_data_" + name); var log = new DiagnosticLog(Path.Combine(directory, "logs")); var git = new GitClient(log, _root);
        var journal = new OperationJournal(Path.Combine(directory, "coord")); var operations = new RepositoryOperations(git, log, journal); var store = new QueueStore(Path.Combine(directory, "queue"));
        var area = Path.Combine(workspace, "work"); var adapter = new CodexAdapter(Path.Combine(directory, "profile")) { FixtureProcess = () => FixtureStart(mode == "accountdrift" ? "status" : mode, area), FixtureQualified = true };
        var settings = new CodexSettings(Environment.ProcessPath!, "fixture-model", "low"); store.SaveCodexSettings(settings); await adapter.CheckAsync(settings);
        var scope = new AgentScope(git, operations, journal, new(), store, adapter); var executor = new CodexExecutor(store, adapter, scope, journal);
        var runner = new QueueRunner(store, git, operations, journal, new(), log, executor);
        var identity = await operations.IdentityAsync(source, new(), default); var task = Draft(store, identity, "implementation");
        if (prepare) task = store.Amend(task with { Target = "codex/" + name }, task.RecordVersion);
        task = store.ConsentAgent(task.Identifier, task.RecordVersion, (await scope.ReviewAsync(task, workspace, area, [], prepareIfMissing: prepare)) with { UsageConsent = true });
        task = store.Submit(task.Identifier, task.RecordVersion);
        if (mode == "accountdrift") adapter.FixtureProcess = () => FixtureStart("accountdrift", area);
        return new(store, runner, adapter, scope, operations, journal, task, workspace, area);
    }

    /// <summary>Verifies actual edits, unchanged metadata, one-turn status and unsatisfied implementation dependencies.</summary>
    private static async Task AgentCompletionAsync()
    {
        var fixture = await AgentServicesAsync("completion", "success"); using var runner = fixture.Runner;
        var dependent = Draft(fixture.Store, fixture.Task.Repository);
        dependent = fixture.Store.Amend(dependent with { Dependencies = [new(fixture.Task.Identifier, fixture.Task.Revision)] }, dependent.RecordVersion); fixture.Store.Submit(dependent.Identifier, dependent.RecordVersion);
        runner.Resume(); await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == "AWAITING_REVIEW", "Implementation did not stop awaiting review."); await runner.StopAsync(false);
        var task = fixture.Store.Task(fixture.Task.Identifier); var attempt = fixture.Store.Attempts(task.Identifier).Single(); var result = fixture.Store.AgentRun(attempt.Identifier)!;
        Assert(File.Exists(Path.Combine(fixture.Area, "result.txt")) && result.ProviderOutcome == "completed" && result.ResultSnapshot.Length > 0, "Actual provider result was not inspected.");
        Assert(task.Validation == "Not run" && task.Integration == "Not run" && fixture.Store.Task(dependent.Identifier).State == "QUEUED", "Implementation falsely completed validation or dependency.");
        Assert(fixture.Store.Processes(attempt.Identifier).All(OwnedChildProcess.IsStopped), "Owned provider descendants survived result publication.");
        Assert(runner.Failure.Length == 0 && File.ReadAllLines(Path.Combine(fixture.Area, "turn-sends.txt")).Length == 1, "One-turn execution produced a late error or duplicate send.");
        Assert(fixture.Store.AgentActivity(task.Identifier).Any(value => value.Contains("[REDACTED]")) && fixture.Store.AgentActivity(task.Identifier).All(value => !value.Contains("sk-synthetic")), "Fragmented public credentials leaked before complete-message redaction.");
        var before = JsonSerializer.Deserialize<AgentChangeSnapshot>(task.AgentConsent!.InitialSnapshot)!; var after = await fixture.Scope.SnapshotAsync(fixture.Workspace);
        Assert(AgentScope.Violation(task.AgentConsent, before, after) == "", "In-scope result violated protected metadata.");
        await File.AppendAllTextAsync(Path.Combine(fixture.Area, "result.txt"), "External edit");
        Assert((await fixture.Scope.SnapshotAsync(fixture.Workspace)).Identity != JsonSerializer.Deserialize<AgentChangeSnapshot>(result.ResultSnapshot)!.Identity, "Changed result did not become stale.");
    }

    /// <summary>Checks durable decisions precede replies and rejects stale, broad and duplicate grants.</summary>
    private static async Task AgentDecisionsAsync()
    {
        foreach (var mode in new[] { "approval", "input" })
        {
            var fixture = await AgentServicesAsync(mode, mode); using var runner = fixture.Runner; runner.Resume();
            using (var unsafeRename = JsonDocument.Parse(JsonSerializer.Serialize(new { changes = new[] { new { path = Path.Combine(fixture.Area, "input.txt"), kind = new { type = "update", move_path = Path.Combine(fixture.Workspace, ".git") } } } })))
                Assert(!CodexExecutor.InScopeFileItem(fixture.Task.AgentConsent! with { TaskArea = fixture.Workspace }, unsafeRename.RootElement), "Rename destination bypassed a protected metadata subtree within the writable root.");
            await UntilAsync(() => fixture.Store.AgentApprovals().Any(value => value.State == "PENDING"), "Human request did not become durable.");
            var approval = fixture.Store.AgentApprovals().Single(); var attempt = fixture.Store.Active()!;
            Assert(!File.Exists(Path.Combine(fixture.Area, "result.txt")), "Provider effect preceded human answer.");
            await ExpectFailureAsync(() => Task.Run(() => fixture.Store.DecideAgentApproval(attempt, approval.Identifier, "stale-connection", approval.Fingerprint, "accept")), "Stale connection granted approval.");
            await ExpectFailureAsync(() => Task.Run(() => fixture.Journal.Acquire(fixture.Task.Repository).Dispose()), "Global mutation gate was released during human wait.");
            if (mode == "approval")
            {
                Assert(approval.CanAccept, "Known in-scope path could not be approved.");
                fixture.Store.DecideAgentApproval(attempt, approval.Identifier, approval.ConnectionIdentifier, approval.Fingerprint, "accept");
                await ExpectFailureAsync(() => Task.Run(() => fixture.Store.DecideAgentApproval(attempt, approval.Identifier, approval.ConnectionIdentifier, approval.Fingerprint, "accept")), "Duplicate grant accepted.");
            }
            else
            {
                await ExpectFailureAsync(() => Task.Run(() => fixture.Store.AnswerAgentInput(attempt, approval.Identifier, approval.ConnectionIdentifier, approval.Fingerprint, new Dictionary<string, string[]>())), "Missing user answer invented.");
                fixture.Store.AnswerAgentInput(attempt, approval.Identifier, approval.ConnectionIdentifier, approval.Fingerprint, new Dictionary<string, string[]> { ["detail"] = ["Explicit synthetic answer"] });
            }
            await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == "AWAITING_REVIEW", "Human decision did not complete one scoped turn."); await runner.StopAsync(false);
            Assert(File.ReadAllText(Path.Combine(fixture.Area, "rpc-reply.txt")).Contains(mode == "approval" ? "accept" : "Explicit synthetic answer"), "Wrong RPC decision was sent.");
        }
    }

    /// <summary>Checks cancellation stop proof, unknown safety denial, scope violations and ambiguous dispatch without automatic replay.</summary>
    private static async Task AgentFailuresAsync()
    {
        foreach (var mode in new[] { "hold", "approval-cancel", "unknown", "outside", "lost-turn", "modeldrift", "accountdrift" })
        {
            var fixture = await AgentServicesAsync(mode, mode); using var runner = fixture.Runner; runner.Resume();
            if (mode == "hold")
            {
                await UntilAsync(() => fixture.Store.Attempts().Any(attempt => fixture.Store.AgentRun(attempt.Identifier)?.TurnIdentifier is not null), "Turn did not become identifiable."); runner.Cancel(fixture.Task.Identifier);
            }
            if (mode == "approval-cancel") { await UntilAsync(() => fixture.Store.AgentApprovals().Count > 0, "Approval wait never started."); runner.Cancel(fixture.Task.Identifier); }
            var expected = mode is "hold" or "approval-cancel" ? "CANCELLED" : mode is "modeldrift" or "accountdrift" ? "FAILED" : "BLOCKED";
            await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == expected, mode + " did not retain the correct outcome barrier.", 120); await runner.StopAsync(false);
            var attempt = fixture.Store.Attempts().Single(); Assert(fixture.Store.Processes(attempt.Identifier).All(OwnedChildProcess.IsStopped), "Cancellation/error retained an owned running job.");
            Assert(fixture.Store.AgentApprovals().All(value => value.State != "PENDING"), "Lost connection approval survived.");
            if (mode == "lost-turn")
            {
                Assert(fixture.Store.AgentRun(attempt.Identifier)!.Phase == "TURN_SEND_INTENT", "Ambiguous turn lost its durable send intent.");
                await runner.ReconcileAsync(); Assert(fixture.Store.Task(fixture.Task.Identifier).State == "BLOCKED" && fixture.Store.Attempts().Count == 1, "Recovery replayed an unknown turn.");
            }
            if (mode is "modeldrift" or "accountdrift") Assert(!File.Exists(Path.Combine(fixture.Area, "turn-sends.txt")), "Changed account/model sent an unapproved model turn.");
        }
    }

    /// <summary>Pauses a real runner process at the ambiguity boundary until the parent terminates it.</summary>
    private static async Task<int> AgentCrashWorkerAsync(string[] arguments)
    {
        _root = arguments[1]; var directory = arguments[2]; var area = arguments[3]; var signal = arguments[4];
        var log = new DiagnosticLog(Path.Combine(directory, "crash-logs")); var git = new GitClient(log, _root); var journal = new OperationJournal(Path.Combine(directory, "coord"));
        var store = new QueueStore(Path.Combine(directory, "queue")); var operations = new RepositoryOperations(git, log, journal);
        var adapter = new CodexAdapter(Path.Combine(directory, "profile")) { FixtureProcess = () => FixtureStart("success", area), FixtureQualified = true };
        await adapter.CheckAsync(store.ReadCodexSettings()); var scope = new AgentScope(git, operations, journal, new(), store, adapter);
        CodexExecutor.TestBoundary = _ => { File.WriteAllText(signal, "response received; identity not committed"); Console.In.ReadLine(); };
        using var runner = new QueueRunner(store, git, operations, journal, new(), log, new CodexExecutor(store, adapter, scope, journal)); runner.Resume(); await Task.Delay(60000); return 7;
    }

    /// <summary>Kills an actual worker after dispatch and verifies restart retains uncertainty instead of submitting again.</summary>
    private static async Task AgentCrashAsync()
    {
        var fixture = await AgentServicesAsync("worker-crash", "success"); fixture.Runner.Dispose();
        var directory = Path.GetDirectoryName(Path.GetDirectoryName(fixture.Store.DatabasePath))!; var signal = Path.Combine(directory, "crash-boundary.txt");
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, WorkingDirectory = _root };
        foreach (var argument in new[] { "--agent-crash-worker", _root, directory, fixture.Area, signal }) start.ArgumentList.Add(argument);
        using var worker = Process.Start(start)!;
        try
        {
            await UntilAsync(() => File.Exists(signal), "Crash worker never reached turn ambiguity boundary."); worker.Kill(); await worker.WaitForExitAsync();
        }
        finally { if (!worker.HasExited) { worker.Kill(true); await worker.WaitForExitAsync(); } }
        var attempt = fixture.Store.Active()!;
        await UntilAsync(() => fixture.Store.Processes(attempt.Identifier).All(OwnedChildProcess.IsStopped), "Crash left owned descendants running.");
        var log = new DiagnosticLog(Path.Combine(directory, "recovery-logs")); var git = new GitClient(log, _root);
        using var recovered = new QueueRunner(fixture.Store, git, fixture.Operations, fixture.Journal, new(), log, new CodexExecutor(fixture.Store, fixture.Adapter, fixture.Scope, fixture.Journal));
        Assert(fixture.Store.Control("startup_hold") == "true", "Restart automatically resumed queued agent work.");
        await recovered.ReconcileAsync();
        Assert(fixture.Store.Task(fixture.Task.Identifier).State == "BLOCKED" && fixture.Store.Attempts().Count == 1 && File.ReadAllLines(Path.Combine(fixture.Area, "turn-sends.txt")).Length == 1, "Crash recovery replayed a possibly dispatched turn.");
    }

    /// <summary>Checks backup migration without touching a live queue and proves edited task revisions invalidate consent.</summary>
    private static async Task AgentMigrationAsync()
    {
        var fixture = await AgentServicesAsync("migration", "success"); using var runner = fixture.Runner;
        var another = Draft(fixture.Store, fixture.Task.Repository, "implementation");
        await ExpectFailureAsync(() => Task.Run(() => fixture.Store.ConsentAgent(another.Identifier, another.RecordVersion, fixture.Task.AgentConsent!)), "Consent rebound to a different task.");
        await ExpectFailureAsync(() => Task.Run(() => fixture.Store.ConsentAgent(fixture.Task.Identifier, fixture.Task.RecordVersion, fixture.Task.AgentConsent! with { UsageConsent = false })), "Missing account usage approval was accepted.");
        await GitAsync(fixture.Task.Repository.Root, "config", "--local", "fixture.changed", "true");
        await ExpectFailureAsync(() => fixture.Scope.CheckConsentAsync(fixture.Task, default), "Configuration drift retained agent scope consent.");
        Assert((await fixture.Scope.ConfigurationViolationAsync(fixture.Task.AgentConsent!)).Length > 0, "Actual protected configuration mutation was absent from result inspection.");
        var amended = fixture.Store.Amend(fixture.Task with { Instructions = "Amended synthetic scope" }, fixture.Task.RecordVersion);
        Assert(amended.AgentConsent is null, "Task edit retained prior scope consent.");
        using (var connection = new SqliteConnection("Data Source=" + fixture.Store.DatabasePath))
        {
            connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "DROP TABLE agent_runs; DROP TABLE agent_approvals; DROP TABLE agent_events; DELETE FROM controls WHERE name='codex_settings'; PRAGMA user_version=2;"; command.ExecuteNonQuery();
        }
        var upgraded = new QueueStore(Path.GetDirectoryName(fixture.Store.DatabasePath)!, fixture.Journal);
        Assert(upgraded.Tasks().Count == 2 && upgraded.ReadCodexSettings() == new CodexSettings(), "Schema upgrade lost native tasks or settings default.");
        Assert(Directory.GetFiles(Path.GetDirectoryName(upgraded.DatabasePath)!, "*.schema2_*.backup").Length == 1, "Schema 2 consistent backup missing.");
    }

    /// <summary>Checks the installed executable with a fresh signed-out profile and no model turn, login, setup or real credential reads.</summary>
    private static async Task InstalledCodexAsync()
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "OpenAI", "Codex", "bin", "codex.exe");
        var evidence = new Dictionary<string, object?> { ["realProviderInference"] = "NOT_RUN: explicit account/usage approval absent", ["nativeFileEditIsolation"] = "BLOCKED: native sandbox requires update and actual edit route qualification", ["toolNetwork"] = "NOT_QUALIFIED", ["sandboxSetupPerformed"] = false };
        if (!File.Exists(executable) || CodexAdapter.Hash(File.ReadAllBytes(executable)) != CodexAdapter.ExecutableHash) { evidence["status"] = "BLOCKED: optional installed executable unavailable or different from the pinned contract; native qualification uses an explicitly selected matching CLI"; }
        else
        {
            var adapter = new CodexAdapter(Path.Combine(_root, "installed_codex_profile"));
            var settings = new CodexSettings(executable);
            var connection = await adapter.CheckAsync(settings);
            Assert(connection.State == "SIGNED_OUT", "Fresh provider profile unexpectedly used a real signed-in account.");
            evidence["toolVersion"] = connection.ToolVersion; evidence["executableSha256"] = connection.ExecutableHash; evidence["schemaSha256"] = connection.SchemaHash; evidence["sandboxReadiness"] = connection.SandboxStatus;
            evidence["status"] = "PASS: initialize/account/read/model/list/readiness; no turn or login";
            Assert(adapter.ExecutionBlocker(settings).Length > 0, "Fresh unqualified provider allowed execution.");
        }
        await File.WriteAllTextAsync(Path.Combine(_root, "codex-local-readiness.json"), JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }));
    }
}
