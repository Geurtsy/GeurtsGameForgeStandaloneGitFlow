// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text.Json;
using GeurtsGameForge.GitFlow;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    /// <summary>Lists consequential review/integration/report/migration boundaries using only synthetic local fixtures.</summary>
    private static IEnumerable<(string Name, Func<Task> Run)> MilestoneFiveChecks() =>
    [
        ("M5 Real reviewed task commit, candidate validation, local transfer and exact CAS integration", ReviewPipelineAsync),
        ("M5 True merge, conflicts, stale inputs, tampered evidence and atomic old-target race", ReviewSafetyAsync),
        ("M5 Real worker crash after target update, reconciliation and integrated dependencies", ReviewCrashAsync),
        ("M5 Structured reports, optional Unity metadata, schema 3 backup and installed payload guards", ReviewContractsAsync),
        ("M5 Validation command contract, real owned cancellation, receipt failure and scope guards", ValidationSandboxContractsAsync)
    ];

    /// <summary>Contains a stopped real M4 synthetic result and the same existing queue owner extended with review stages.</summary>
    private sealed record ReviewFixture(AgentFixture Agent, ReviewWorkflow Workflow, QueueRunner Runner, string Destination);

    /// <summary>Creates an actual M4 fixture turn and independent bare target, never a production model or game repository.</summary>
    private static async Task<ReviewFixture> ReviewServicesAsync(string name)
    {
        var fixture = await AgentServicesAsync("m5_" + name, "success");
        var destination = Path.Combine(_root, "bare_" + name); await GitAsync(fixture.Task.Repository.Root, "clone", "--bare", fixture.Task.Repository.Root, destination);
        using (var first = fixture.Runner)
        {
            first.Resume(); await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == "AWAITING_REVIEW", "M4 result fixture did not complete.", 120); await first.StopAsync(false);
        }
        var data = Path.GetDirectoryName(Path.GetDirectoryName(fixture.Store.DatabasePath))!;
        var log = new DiagnosticLog(Path.Combine(data, "review-logs")); var git = new GitClient(log, _root);
        var workflow = new ReviewWorkflow(fixture.Store, git, fixture.Operations, fixture.Journal, fixture.Scope, fixture.Adapter, new());
        return new(fixture, workflow, new QueueRunner(fixture.Store, git, fixture.Operations, fixture.Journal, new(), log, new CodexExecutor(fixture.Store, fixture.Adapter, fixture.Scope, fixture.Journal), workflow), destination);
    }

    /// <summary>Captures only explicitly selected actual output through existing M2 staging/commit review and binds its verified H.</summary>
    private static async Task<ReviewedSource> CaptureReviewSourceAsync(ReviewFixture fixture)
    {
        await ActAsync(fixture.Agent.Operations, fixture.Agent.Workspace, "stage", ["work/result.txt"]);
        await ActAsync(fixture.Agent.Operations, fixture.Agent.Workspace, "commit", argument: "Reviewed synthetic task output");
        var source = await fixture.Workflow.ReviewSourceAsync(fixture.Agent.Task.Identifier);
        await fixture.Workflow.SelectSourceAsync(source, source.Head);
        var selected = fixture.Agent.Store.ReviewRecords<ReviewedSource>("sources", source.TaskIdentifier).Last();
        Assert(selected.Actor.Contains(Environment.UserName) && selected.SelectedAt is not null, "Source selection omitted the actual reviewer/session or decision timestamp."); return selected;
    }

    /// <summary>Prepares the exact source/target candidate via one explicit review-stage claim.</summary>
    private static async Task<IntegrationCandidate> PrepareReviewAsync(ReviewFixture fixture, ReviewedSource source, string strategy = "fast_forward", string suffix = "candidate")
    {
        var destination = await fixture.Workflow.InspectDestinationAsync(fixture.Destination, "refs/heads/trunk", true);
        var plan = await fixture.Workflow.PlanCandidateAsync(source.Identifier, destination, Path.Combine(_root, "m5_" + suffix + "_" + Guid.NewGuid().ToString("N")[..6]), strategy);
        var operation = fixture.Workflow.ApproveOperation(source.TaskIdentifier, "prepare", plan.Identifier, true);
        await fixture.Runner.ExecuteReviewAsync(operation);
        return fixture.Agent.Store.ReviewRecords<IntegrationCandidate>("candidates").Last();
    }

    /// <summary>Runs a real explicit integrity profile; test content assertions are separate from product software-test claims.</summary>
    private static async Task<ValidationEvidence> ValidateReviewAsync(ReviewFixture fixture, IntegrationCandidate candidate, bool requireManual = false)
    {
        var profile = ReviewWorkflow.GitIntegrityProfile(); if (!requireManual) profile = profile with { ManualRequirements = [] };
        var consent = await fixture.Workflow.ReviewValidationAsync(candidate.Identifier, profile);
        fixture.Workflow.ApproveValidation(consent, true);
        await fixture.Runner.ExecuteReviewAsync(fixture.Workflow.ApproveOperation(candidate.Plan.Source.TaskIdentifier, "validate", consent.Identifier, true));
        return fixture.Agent.Store.ReviewRecords<ValidationEvidence>("validations").Last();
    }

    /// <summary>Records distinct local transfer and final approval actions; neither resumes an agent.</summary>
    private static async Task<IntegrationApproval> PublishAndApproveAsync(ReviewFixture fixture, IntegrationCandidate candidate)
    {
        var publication = fixture.Workflow.ApproveLocalPublication(candidate.Identifier, true);
        await fixture.Runner.ExecuteReviewAsync(fixture.Workflow.ApproveOperation(candidate.Plan.Source.TaskIdentifier, "publish", publication.Identifier, true));
        var approval = await fixture.Workflow.ReviewIntegrationAsync(candidate.Identifier);
        fixture.Workflow.ApproveIntegration(approval, approval.Commit, true); return approval;
    }

    /// <summary>Proves the actual workflow preserves unrelated staged/working files and advances only the approved bare ref.</summary>
    private static async Task ReviewPipelineAsync()
    {
        var fixture = await ReviewServicesAsync("pipeline"); using var runner = fixture.Runner;
        var sourceBefore = await PrimaryCheckoutAsync(fixture.Agent.Task.Repository.Root);
        await File.AppendAllTextAsync(Path.Combine(fixture.Agent.Workspace, "tracked.txt"), "Unrelated retained work\n");
        await GitAsync(fixture.Agent.Workspace, "add", "tracked.txt");
        await ExpectFailureAsync(() => fixture.Workflow.ReviewSourceAsync(fixture.Agent.Task.Identifier), "Unrelated staged content silently entered a task commit.");
        await ActAsync(fixture.Agent.Operations, fixture.Agent.Workspace, "unstage", ["tracked.txt"]);
        var source = await CaptureReviewSourceAsync(fixture);
        Assert((await GitAsync(fixture.Agent.Workspace, "show", source.Head + ":tracked.txt")) == (await GitAsync(fixture.Agent.Task.Repository.Root, "show", "HEAD:tracked.txt")), "Unselected tracked content entered H.");
        Assert(File.ReadAllText(Path.Combine(fixture.Agent.Workspace, "tracked.txt")).Contains("Unrelated retained work"), "Retained work was discarded.");
        var candidate = await PrepareReviewAsync(fixture, source);
        Assert(candidate.Commit == source.Head && (await GitAsync(fixture.Destination, "rev-parse", "refs/heads/trunk")).Trim() == candidate.Plan.Destination.Target, "Preparation changed target or invented FF content.");
        ReviewWorkflow.TestBoundary = boundary => { if (boundary == "validation_persisted") throw new IOException("Synthetic lost completion after durable validation result"); };
        try { await ExpectFailureAsync(() => ValidateReviewAsync(fixture, candidate, true), "Durable validation completion fault was not exercised."); }
        finally { ReviewWorkflow.TestBoundary = null; }
        var validation = fixture.Agent.Store.ReviewRecords<ValidationEvidence>("validations").Last();
        Assert(fixture.Agent.Store.Task(source.TaskIdentifier).Validation == "Passed" && fixture.Agent.Store.ReviewRecords<ReviewOperation>("operations").Last().State == "VALIDATION_RECONCILED", "Known completed validation was lost or replayed.");
        Assert(validation.State == "Passed" && validation.Passed == 2 && validation.ReportIdentity.Length == 64, "Actual integrity evidence not recorded.");
        await ExpectFailureAsync(() => fixture.Workflow.ReviewIntegrationAsync(candidate.Identifier), "Missing declared manual acceptance granted integration.");
        foreach (var requirement in ReviewWorkflow.GitIntegrityProfile().ManualRequirements) fixture.Workflow.AcceptManual(candidate.Identifier, validation.Policy, requirement, "Synthetic fixture acceptance evidence", true);
        var approval = await PublishAndApproveAsync(fixture, candidate);
        var otherTask = Draft(fixture.Agent.Store, fixture.Agent.Task.Repository, "implementation");
        await ExpectFailureAsync(() => Task.Run(() => fixture.Workflow.ApproveOperation(otherTask.Identifier, "integrate", approval.Identifier, true)), "Approval was rebound to another task.");
        await ExpectFailureAsync(() => Task.Run(() => fixture.Workflow.RecordReviewDecision(otherTask.Identifier, candidate.Identifier, "decline", "Wrong row")), "Review decision was rebound to another task.");
        var operation = fixture.Workflow.ApproveOperation(source.TaskIdentifier, "integrate", approval.Identifier, true);
        await runner.ExecuteReviewAsync(operation);
        Assert(fixture.Agent.Store.Task(source.TaskIdentifier).State == "SUCCEEDED" && fixture.Agent.Store.Task(source.TaskIdentifier).Integration == "Integrated", "Confirmed integration did not advance the implementation outcome.");
        Assert((await GitAsync(fixture.Destination, "show", "refs/heads/trunk:work/result.txt")).Contains("Synthetic actual edit"), "Authoritative destination does not contain C.");
        Assert(await PrimaryCheckoutAsync(fixture.Agent.Task.Repository.Root) == sourceBefore, "Review/integration changed the original checkout.");
        await ExpectFailureAsync(() => runner.ExecuteReviewAsync(operation), "Duplicate action was dispatched.");
        await runner.StopAsync(false);
    }

    /// <summary>Checks the primary checkout's authored files, HEAD and index while allowing explicitly created shared candidate refs/objects.</summary>
    private static async Task<string> PrimaryCheckoutAsync(string root)
    {
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Where(path => !path.StartsWith(Path.Combine(root, ".git") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)).Order()
            .Select(path => path + ":" + CodexAdapter.Hash(File.ReadAllBytes(path)));
        return string.Join('\n', files) + await GitAsync(root, "rev-parse", "HEAD") + CodexAdapter.Hash(File.ReadAllBytes(Path.Combine(root, ".git", "index")));
    }

    /// <summary>Exercises real merge parents, evidence tampering, unknown source changes and the exact-old race after final preflight.</summary>
    private static async Task ReviewSafetyAsync()
    {
        var fixture = await ReviewServicesAsync("safety"); using var runner = fixture.Runner;
        await File.WriteAllTextAsync(Path.Combine(fixture.Agent.Task.Repository.Root, "target-only.txt"), "target\n");
        await GitAsync(fixture.Agent.Task.Repository.Root, "add", "target-only.txt"); await GitAsync(fixture.Agent.Task.Repository.Root, "commit", "-m", "Synthetic target advance");
        await GitAsync(fixture.Destination, "fetch", fixture.Agent.Task.Repository.Root, "refs/heads/trunk:refs/heads/trunk");
        var source = await CaptureReviewSourceAsync(fixture);
        await ExpectFailureAsync(() => PrepareReviewAsync(fixture, source), "Divergence silently rebased or selected a different strategy.");
        var candidate = await PrepareReviewAsync(fixture, source, "merge");
        var parents = (await GitAsync(candidate.Plan.Workspace, "rev-list", "--parents", "-n", "1", candidate.Commit)).Trim().Split(' ');
        Assert(parents.Length == 3 && parents[1] == candidate.Plan.Destination.Target && parents[2] == source.Head, "True merge has wrong parents.");
        var validation = await ValidateReviewAsync(fixture, candidate);
        var originalReport = File.ReadAllBytes(validation.Report); await File.WriteAllTextAsync(validation.Report, "tampered");
        await ExpectFailureAsync(() => fixture.Workflow.ReviewIntegrationAsync(candidate.Identifier), "Tampered evidence granted integration.");
        await File.WriteAllBytesAsync(validation.Report, originalReport);
        var approval = await PublishAndApproveAsync(fixture, candidate);
        var targetBefore = candidate.Plan.Destination.Target;
        ReviewWorkflow.TestBoundary = boundary =>
        {
            if (boundary != "after_integration_preflight") return;
            // Move to another ancestor of C: a generic fast-forward push would incorrectly accept this stale review.
            GitAsync(fixture.Destination, "update-ref", "refs/heads/trunk", source.Head, targetBefore).GetAwaiter().GetResult();
        };
        try { await runner.ExecuteReviewAsync(fixture.Workflow.ApproveOperation(source.TaskIdentifier, "integrate", approval.Identifier, true)); }
        finally { ReviewWorkflow.TestBoundary = null; }
        Assert((await GitAsync(fixture.Destination, "rev-parse", "refs/heads/trunk")).Trim() == source.Head && fixture.Agent.Store.Task(source.TaskIdentifier).Integration != "Integrated", "Expected-old CAS failed to reject another ancestor race.");
        await File.AppendAllTextAsync(Path.Combine(candidate.Plan.Workspace, "work", "result.txt"), "external edit\n");
        await ExpectFailureAsync(() => fixture.Workflow.ReviewIntegrationAsync(candidate.Identifier), "Changed candidate retained valid approval.");
        await File.WriteAllBytesAsync(Path.Combine(fixture.Agent.Task.Repository.Root, "work", "result.txt"), [0, 1, 2, 3, 4]);
        await GitAsync(fixture.Agent.Task.Repository.Root, "add", "work/result.txt"); await GitAsync(fixture.Agent.Task.Repository.Root, "commit", "-m", "Synthetic binary conflict target");
        var conflictTarget = (await GitAsync(fixture.Agent.Task.Repository.Root, "rev-parse", "HEAD")).Trim();
        await GitAsync(fixture.Destination, "fetch", fixture.Agent.Task.Repository.Root, conflictTarget);
        await GitAsync(fixture.Destination, "update-ref", "refs/heads/trunk", conflictTarget, source.Head);
        var conflict = await PrepareReviewAsync(fixture, source, "merge", "conflict");
        Assert(conflict.State == "CONFLICT_OR_FAILED" && (await GitAsync(conflict.Plan.Workspace, "ls-files", "--unmerged")).Length > 0, "Actual binary/add conflict was hidden or auto-resolved.");
        Assert((await GitAsync(fixture.Destination, "rev-parse", "refs/heads/trunk")).Trim() == conflictTarget, "Conflicted preparation changed the target.");
        await GitAsync(conflict.Plan.Workspace, "checkout", "--theirs", "--", "work/result.txt");
        await GitAsync(conflict.Plan.Workspace, "add", "work/result.txt"); await GitAsync(conflict.Plan.Workspace, "commit", "-m", "Synthetic explicit conflict repair");
        var repairedHead = (await GitAsync(conflict.Plan.Workspace, "rev-parse", "HEAD")).Trim();
        var repaired = await fixture.Workflow.AdoptRepairedCandidateAsync(conflict.Identifier, repairedHead);
        Assert(repaired.Identifier != conflict.Identifier && repaired.Commit == repairedHead, "Repair reused the conflicted candidate identity.");
        await ExpectFailureAsync(() => fixture.Workflow.ReviewIntegrationAsync(repaired.Identifier), "Manual repair inherited old validation.");
        var blockedProfile = new ValidationProfile("synthetic_compile", "1", "compile", Environment.ProcessPath!, [], ".", [], [], "compile_exit", 10, true, false, []);
        var blockedConsent = await fixture.Workflow.ReviewValidationAsync(repaired.Identifier, blockedProfile); fixture.Workflow.ApproveValidation(blockedConsent, true);
        await runner.ExecuteReviewAsync(fixture.Workflow.ApproveOperation(source.TaskIdentifier, "validate", blockedConsent.Identifier, true));
        var blocked = fixture.Agent.Store.ReviewRecords<ValidationEvidence>("validations").Last();
        Assert(blocked.State == "Blocked" && blocked.Detail.Contains("containment unqualified"), "Unqualified validation executed or reported a pass.");
        var weaker = await fixture.Workflow.ReviewValidationAsync(repaired.Identifier, ReviewWorkflow.GitIntegrityProfile());
        await ExpectFailureAsync(() => Task.Run(() => fixture.Workflow.ApproveValidation(weaker, true)), "Required policy was weakened after a blocked run.");
        await runner.StopAsync(false);
    }

    /// <summary>Terminates a real worker after actual ref update, then reconciles the authoritative effect without another commit/ref mutation.</summary>
    private static async Task ReviewCrashAsync()
    {
        var fixture = await ReviewServicesAsync("crash");
        var source = await CaptureReviewSourceAsync(fixture); var candidate = await PrepareReviewAsync(fixture, source); await ValidateReviewAsync(fixture, candidate);
        var approval = await PublishAndApproveAsync(fixture, candidate);
        var operation = fixture.Workflow.ApproveOperation(source.TaskIdentifier, "integrate", approval.Identifier, true);
        await fixture.Runner.StopAsync(false); fixture.Runner.Dispose();
        var data = Path.GetDirectoryName(Path.GetDirectoryName(fixture.Agent.Store.DatabasePath))!; var signal = Path.Combine(data, "review-crash.txt");
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
        foreach (var arg in new[] { "--review-crash-worker", _root, data, operation.Identifier, signal }) start.ArgumentList.Add(arg);
        using var worker = Process.Start(start)!;
        try { await UntilAsync(() => File.Exists(signal), "Review crash worker did not reach actual target-update boundary.", 180); worker.Kill(); await worker.WaitForExitAsync(); }
        finally { if (!worker.HasExited) { worker.Kill(true); await worker.WaitForExitAsync(); } }
        var attempt = fixture.Agent.Store.Active()!;
        await UntilAsync(() => fixture.Agent.Store.Processes(attempt.Identifier).All(OwnedChildProcess.IsStopped), "Owned review job survived worker death.");
        var log = new DiagnosticLog(Path.Combine(data, "recovery-logs")); var git = new GitClient(log, _root);
        using var recovered = new QueueRunner(fixture.Agent.Store, git, fixture.Agent.Operations, fixture.Agent.Journal, new(), log, null, fixture.Workflow);
        await recovered.ReconcileAsync();
        Assert(fixture.Agent.Store.Task(source.TaskIdentifier).Integration == "Integrated" && fixture.Agent.Store.Control("startup_hold") == "true", "Known external effect was replayed or startup resumed.");
        Assert(fixture.Agent.Store.ReviewRecords<ReviewOperation>("operations").Last().State == "OBSERVED_INTEGRATED", "Recovery fabricated operation authorship.");
        var dependent = Draft(fixture.Agent.Store, fixture.Agent.Task.Repository, "implementation");
        dependent = fixture.Agent.Store.Amend(dependent with { Dependencies = [new(source.TaskIdentifier, source.Revision)] }, dependent.RecordVersion);
        await ExpectFailureAsync(() => fixture.Workflow.CheckDependenciesAsync(dependent, default), "Frozen stale successor base was silently reinterpreted.");
    }

    /// <summary>Recreates only trusted fixture services in the child; the boundary kills an actual process, not an exception simulation.</summary>
    private static async Task<int> ReviewCrashWorkerAsync(string[] arguments)
    {
        _root = arguments[1]; var data = arguments[2]; var store = new QueueStore(Path.Combine(data, "queue"));
        var log = new DiagnosticLog(Path.Combine(data, "child-review-logs")); var git = new GitClient(log, _root); var journal = new OperationJournal(Path.Combine(data, "coord")); var operations = new RepositoryOperations(git, log, journal);
        var adapter = new CodexAdapter(Path.Combine(data, "profile")); var scope = new AgentScope(git, operations, journal, new(), store, adapter);
        var workflow = new ReviewWorkflow(store, git, operations, journal, scope, adapter, new());
        ReviewWorkflow.TestBoundary = boundary => { if (boundary == "after_target_update") { File.WriteAllText(arguments[4], "actual CAS completed; before persistence"); Console.In.ReadLine(); } };
        using var runner = new QueueRunner(store, git, operations, journal, new(), log, null, workflow);
        await runner.ExecuteReviewAsync(store.ReviewRecords<ReviewOperation>("operations").Single(value => value.Identifier == arguments[3])); return 0;
    }

    /// <summary>Rejects zero/stale/malformed/XXE reports and validates source-matched schema upgrade without real installation.</summary>
    private static async Task ReviewContractsAsync()
    {
        var report = Path.Combine(_root, "results.xml");
        await File.WriteAllTextAsync(report, "<test-run total='0' passed='0' failed='0' skipped='0'/>");
        await ExpectFailureAsync(() => Task.Run(() => ValidationReports.Parse(report, "nunit", true)), "Zero tests passed required testing.");
        await File.WriteAllTextAsync(report, "<!DOCTYPE test-run [<!ENTITY xxe SYSTEM 'file:///C:/secret'>]><test-run total='1' passed='1' failed='0'>&xxe;</test-run>");
        await ExpectFailureAsync(() => Task.Run(() => ValidationReports.Parse(report, "nunit", true)), "External entity was accepted.");
        await File.WriteAllTextAsync(report, "<test-run total='3' passed='1' failed='1' skipped='1'/>");
        Assert(ValidationReports.Parse(report, "nunit", true) == (1, 1, 1), "Structured failures/skips were hidden.");
        var directory = Path.Combine(_root, "schema3"); var store = new QueueStore(directory);
        using (var connection = new SqliteConnection("Data Source=" + store.DatabasePath)) { connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "DROP TRIGGER review_records_immutable_update; DROP TRIGGER review_records_immutable_delete; DROP TABLE review_records; PRAGMA user_version=3;"; command.ExecuteNonQuery(); }
        var upgraded = new QueueStore(directory, new OperationJournal(Path.Combine(_root, "migration_coord")));
        Assert(Directory.GetFiles(directory, "*.schema3_*.backup").Length == 1 && upgraded.Tasks().Count == 0, "Schema 3 backup/upgrade not preserved.");
        var coordination = Path.Combine(_root, "install_coordination"); Directory.CreateDirectory(coordination);
        Assert(InstallationGuard.ProbeQuiescence(coordination).Length == 0, "Idle installation probe was unavailable.");
        using (new FileStream(Path.Combine(coordination, "runner.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) Assert(InstallationGuard.ProbeQuiescence(coordination).Contains("busy"), "Active owner permitted binary replacement.");
        File.WriteAllText(Path.Combine(coordination, "queue_barrier.json"), JsonSerializer.Serialize(new QueueBarrier("fixture", "attempt", "owner", 1)));
        Assert(InstallationGuard.ProbeQuiescence(coordination).Contains("Recovery"), "Unresolved effects permitted upgrade/removal.");
        var unity = Path.Combine(_root, "unity_profile"); Directory.CreateDirectory(unity);
        await ExpectFailureAsync(() => Task.Run(() => UnityValidation.EditModeProfile(unity, ".", "missing.exe")), "Missing actual Unity metadata invented a validation profile.");
    }
}
