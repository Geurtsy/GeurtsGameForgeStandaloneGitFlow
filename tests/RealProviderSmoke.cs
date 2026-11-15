// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Runs one explicitly approved synthetic task through the production adapter; no authentication, sandbox bypass or automatic tool grant exists.</summary>
    private static async Task<int> RunRealSmokeAsync(string[] arguments)
    {
        try
        {
            if (arguments.Length != 5) throw new IOException("Expected --run-real-smoke FIXTURE PROFILE CODEX_EXE CONSENT_JSON. Nothing was dispatched.");
            var root = Path.GetFullPath(arguments[1]); var profile = Path.GetFullPath(arguments[2]);
            if (!AgentScope.Contains(Path.GetTempPath(), root) || root == Path.TrimEndingDirectorySeparator(Path.GetTempPath())) throw new IOException("Only a prepared disposable TEMP child is accepted.");
            RepositoryOperations.RejectLinks(root); RepositoryOperations.RejectLinks(profile);
            var baseline = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root, "baseline.json"))).RootElement.Clone();
            var consent = JsonSerializer.Deserialize<SmokeUsageConsent>(await File.ReadAllTextAsync(arguments[4]), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new IOException("Missing explicit usage consent.");
            var workspace = Path.Combine(root, "task"); var source = Path.Combine(root, "source"); var area = Path.Combine(workspace, "work");
            if (!consent.Approved || consent.Provider != "OpenAI Codex App Server" || consent.Usage != "One bounded synthetic task turn only; no retries or paid fallback" || consent.DataScope != workspace || consent.Profile != profile
                || consent.ExecutableSha256 != CodexAdapter.ExecutableHash || consent.SchemaSha256 != CodexAdapter.SchemaHash || consent.Policy != CodexAdapter.PolicyVersion
                || consent.ApprovedAt is null || consent.ApprovedAt > DateTimeOffset.UtcNow || DateTimeOffset.UtcNow - consent.ApprovedAt > TimeSpan.FromHours(1)) throw new IOException("Current exact account/model/profile/data/tool/usage consent is required. Nothing dispatched.");
            if (CodexAdapter.Text(baseline, "root") != root || CodexAdapter.Text(baseline, "source") != source || CodexAdapter.Text(baseline, "worktree") != workspace
                || CodexAdapter.Text(baseline, "expected") != "milestone4-smoke-complete\n") throw new IOException("Synthetic fixture identity differs from its prepared baseline.");
            foreach (var path in new[] { source, workspace, area, Path.Combine(root, "smoke-queue") }) RepositoryOperations.RejectLinks(path);
            var executable = Path.GetFullPath(arguments[3]); var settings = new CodexSettings(executable, consent.Model, consent.Reasoning);
            var adapter = new CodexAdapter(profile); var connection = await adapter.CheckAsync(settings);
            if (connection.AccountReference != consent.AccountReference) throw new IOException("Approved account differs from current provider identity.");
            var blocker = adapter.ExecutionBlocker(settings); if (blocker.Length > 0) throw new IOException(blocker);
            var log = new DiagnosticLog(Path.Combine(root, "smoke-logs")); var git = new GitClient(log, root); var journal = new OperationJournal();
            var operations = new RepositoryOperations(git, log, journal); var preferences = new ApplicationPreferences();
            var identity = await operations.IdentityAsync(source, preferences, default);
            if ((await operations.ReadAsync(source, preferences, ["remote"], default)).Trim().Length > 0
                || (await operations.ReadAsync(workspace, preferences, ["status", "--porcelain=v1", "--untracked-files=all"], default)).Trim().Length > 0
                || (await operations.ReadAsync(workspace, preferences, ["rev-parse", "HEAD"], default)).Trim() != CodexAdapter.Text(baseline, "head")
                || File.ReadAllText(Path.Combine(area, "result.txt")) != "synthetic-start\n") throw new IOException("Use a fresh unchanged synthetic fixture without remotes.");
            var store = new QueueStore(Path.Combine(root, "smoke-queue"));
            if (store.Tasks().Count != 0) throw new IOException("This fixture already has task history; no automatic retry or replay.");
            store.SaveCodexSettings(settings);
            var scope = new AgentScope(git, operations, journal, preferences, store, adapter);
            var identifier = Guid.NewGuid().ToString("N");
            var task = store.Create(new(identifier, identifier, "implementation", "Milestone 4 explicitly approved synthetic smoke",
                "Change only work/result.txt to the exact text milestone4-smoke-complete followed by one LF. Do not stage, commit, download, access tool network or spawn agents. Stop after one turn.",
                "Only work/result.txt differs; HEAD, index and refs unchanged. Validation and integration remain Not run.", identity, BaseRevision: CodexAdapter.Text(baseline, "head")!));
            var reviewed = await scope.ReviewAsync(task, workspace, area, []);
            if (reviewed.InstructionSources.Length != 0) throw new IOException("Synthetic-only smoke refuses inherited AGENTS/instruction files; no provider turn was dispatched. Review a clean fixture context first.");
            task = store.ConsentAgent(task.Identifier, task.RecordVersion, reviewed with { UsageConsent = true }); task = store.Submit(task.Identifier, task.RecordVersion);
            using var runner = new QueueRunner(store, git, operations, journal, preferences, log, new CodexExecutor(store, adapter, scope, journal));
            var displayed = 0; var clock = Stopwatch.StartNew(); runner.Resume();
            while (store.Task(task.Identifier).State is "QUEUED" or "RUNNING" or "CANCEL_REQUESTED")
            {
                foreach (var activity in store.AgentActivity(task.Identifier).Skip(displayed)) { Console.WriteLine(activity); displayed++; }
                if (store.Active() is { } active)
                foreach (var request in store.AgentApprovals(active.Identifier).Where(value => value.State == "PENDING"))
                {
                    // The tiny smoke requires no expansion or invented answer. A request is retained and declined once.
                    store.DecideAgentApproval(active, request.Identifier, request.ConnectionIdentifier, request.Fingerprint, request.Method == "item/tool/requestUserInput" ? "cancel" : "decline");
                }
                if (clock.Elapsed > TimeSpan.FromMinutes(3)) { runner.Cancel(task.Identifier); break; }
                await Task.Delay(100);
            }
            await runner.StopAsync(true);
            var attempts = store.Attempts(task.Identifier); var attempt = attempts.SingleOrDefault(); var run = attempt is null ? null : store.AgentRun(attempt.Identifier);
            var result = new { state = store.Task(task.Identifier).State, attempts = attempts.Count, run, realProviderTurnsIntended = attempts.Count, usage = run?.Usage ?? "Unknown", validation = "Not run", integration = "Not run", fixture = root };
            await File.WriteAllTextAsync(Path.Combine(root, "real-provider-result.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("Actual provider/task evidence: " + Path.Combine(root, "real-provider-result.json"));
            return store.Task(task.Identifier).State == "AWAITING_REVIEW" && attempts.Count == 1 ? 0 : 1;
        }
        catch (Exception exception) { Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message)); return 1; }
    }

    /// <summary>Requires current deliberate account/model/data/usage approval; a template never grants execution.</summary>
    private sealed record SmokeUsageConsent(bool Approved, string AccountReference, string Model, string Reasoning, string Provider, string Usage,
        string DataScope, string Profile, string ExecutableSha256, string SchemaSha256, string Policy, DateTimeOffset? ApprovedAt);
}
