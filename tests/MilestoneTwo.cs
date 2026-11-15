// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using GeurtsGameForge.GitFlow;

/// <summary>Exercises real Milestone 2 actions only in isolated disposable repositories and caches.</summary>
internal static partial class Program
{
    /// <summary>Lists distinct mutation, diff and recovery boundaries required by this milestone.</summary>
    private static IEnumerable<(string Name, Func<Task> Run)> MilestoneTwoChecks() =>
    [
        ("M2 Diff matrix, external-driver isolation and content-free diagnostics", DiffMatrixAsync),
        ("M2 Literal selected staging, partial snapshots, rename and unrelated preservation", SelectedIndexAsync),
        ("M2 Unborn index-only unstage and first commit", UnbornIndexAsync),
        ("M2 Commit exact tree, stale reviews, hooks, signing and identity failures", CommitSafetyAsync),
        ("M2 Local branches, linked workspace creation/adoption and collisions", BranchWorktreesAsync),
        ("M2 Shared ownership, external locks, trust drift and unknown writers", CoordinationAsync),
        ("M2 Interrupted commit/worktree reconciliation and duplicate refusal", ReconciliationAsync),
        ("M2 LFS cached-only content, shared cache and verification reuse", LargeFileCachedAsync),
        ("M2 LFS exact approved download and narrow client defaults", LargeFileDownloadAsync),
        ("M2 LFS corrupt/missing/modified content, cancellation and transfer failure", LargeFileFailuresAsync)
    ];

    /// <summary>Builds a fixture-owned service with no user configuration, credentials or coordination storage.</summary>
    private static (RepositoryOperations Operations, OperationJournal Journal) Services(string name)
    {
        var log = new DiagnosticLog(Path.Combine(_root, "operations-" + name));
        var journal = new OperationJournal(Path.Combine(_root, "coordination"));
        return (new RepositoryOperations(new GitClient(log, _root), log, journal), journal);
    }

    /// <summary>Plans, approves the exact trust fingerprint and executes one explicit fixture operation.</summary>
    private static async Task<OperationRecord> ActAsync(RepositoryOperations operations, string root, string kind,
        string[]? paths = null, string argument = "", string revision = "HEAD", string destination = "")
    {
        var identity = await operations.IdentityAsync(root, new(), default);
        var plan = await operations.PlanAsync(identity, new(), kind, paths ?? [], argument, revision, destination, "Fixture workspace", default);
        var result = await operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default);
        Assert(result.State == "SUCCEEDED", "Operation did not succeed: " + result.State + " " + result.Detail);
        return result;
    }

    /// <summary>Checks correct diff bases, rename identities, binary/oversized summaries and no helper execution.</summary>
    private static async Task DiffMatrixAsync()
    {
        var root = await RepositoryAsync("m2-diff");
        await File.WriteAllBytesAsync(Path.Combine(root, "tracked binary.bin"), [0, 1, 2, 3]);
        await GitAsync(root, "add", "tracked binary.bin"); await GitAsync(root, "commit", "-m", "binary base");
        await File.WriteAllBytesAsync(Path.Combine(root, "tracked binary.bin"), [0, 9, 8, 7]);
        var (operations, _) = Services("diff");
        var identity = await operations.IdentityAsync(root, new(), default);
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "staged private_preview_marker\n");
        await GitAsync(root, "add", "tracked.txt");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "later unstaged\n");
        await GitAsync(root, "mv", "rename.txt", "renamed [file].txt");
        await File.WriteAllBytesAsync(Path.Combine(root, "binary.bin"), [0, 1, 2, 3]);
        await File.WriteAllTextAsync(Path.Combine(root, "oversized.txt"), new string('x', 150000));
        await GitAsync(root, "config", "diff.external", "this-command-must-never-run");
        await GitAsync(root, "config", "diff.guarded.textconv", "this-command-must-never-run");
        await File.WriteAllTextAsync(Path.Combine(root, ".gitattributes"), "tracked.txt diff=guarded filter=guarded\n");
        await GitAsync(root, "config", "filter.guarded.clean", "sh -c 'echo executed > filter-executed; cat'");
        var before = await FingerprintAsync(root);
        var files = (await Client("diff-fixture").InspectAsync(Registration(root), new(), default)).Changes;
        var tracked = files.Single(value => value.Path == "tracked.txt");
        var staged = await operations.PreviewAsync(identity, new(), tracked, true, default);
        var working = await operations.PreviewAsync(identity, new(), tracked, false, default);
        Assert(staged.Text.Contains("staged private_preview_marker") && !staged.Text.Contains("later unstaged"), "Staged diff used working bytes.");
        Assert(working.Text.Contains("later unstaged"), "Working diff omitted later edits.");
        Assert((await operations.PreviewAsync(identity, new(), files.Single(value => value.Path == "binary.bin"), false, default)).Text.StartsWith("Binary"), "Binary preview was fabricated.");
        Assert((await operations.PreviewAsync(identity, new(), files.Single(value => value.Path == "oversized.txt"), false, default)).Text.StartsWith("Oversized"), "Large preview was not bounded.");
        Assert((await operations.PreviewAsync(identity, new(), files.Single(value => value.Path == "tracked binary.bin"), false, default)).Text.Contains("Binary files"), "Tracked binary diff was not summarized.");
        Assert((await operations.PreviewAsync(identity, new(), files.Single(value => value.OriginalPath == "rename.txt"), true, default)).Text.Contains("renamed"), "Rename preview failed.");
        Assert(await FingerprintAsync(root) == before, "Preview mutated the fixture.");
        Assert(!File.Exists(Path.Combine(root, "filter-executed")), "Inspection ran a repository clean filter.");
        var logs = string.Join("", Directory.EnumerateFiles(Path.Combine(_root, "operations-diff", "Logs")).Select(File.ReadAllText));
        Assert(!logs.Contains("private_preview_marker"), "Source contents entered routine logs.");
        await ExpectFailureAsync(() => operations.PreviewAsync(identity, new(), new("../escape", 'M', ' ', null), false, default), "Traversal preview was accepted.");
    }

    /// <summary>Verifies exact literal selections, ordinary asset/meta independence and index-only restoration.</summary>
    private static async Task SelectedIndexAsync()
    {
        var root = await RepositoryAsync("m2-index"); var (operations, _) = Services("index");
        await File.WriteAllTextAsync(Path.Combine(root, "delete.txt"), "delete this fixture file\n");
        await GitAsync(root, "add", "delete.txt"); await GitAsync(root, "commit", "-m", "deletion base");
        File.Delete(Path.Combine(root, "delete.txt"));
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "staged earlier\n"); await GitAsync(root, "add", "tracked.txt");
        await File.WriteAllTextAsync(Path.Combine(root, "other staged.txt"), "second unrelated staged edit\n"); await GitAsync(root, "add", "other staged.txt");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "later edits\n");
        await File.WriteAllTextAsync(Path.Combine(root, "a[1].txt"), "literal\n");
        await File.WriteAllTextAsync(Path.Combine(root, "a1.txt"), "neighbor\n");
        await File.WriteAllTextAsync(Path.Combine(root, "-asset café.txt"), "asset\n");
        await File.WriteAllTextAsync(Path.Combine(root, "-asset café.txt.meta"), "meta\n");
        var stagedBefore = await GitAsync(root, "show", ":tracked.txt");
        await ActAsync(operations, root, "stage", ["a[1].txt", "-asset café.txt"]);
        var index = await GitAsync(root, "ls-files", "--stage");
        Assert(index.Contains("a[1].txt") && !index.Contains("a1.txt") && !index.Contains(".meta"), "Selection broadened into patterns or automatic meta pairing.");
        Assert(await GitAsync(root, "show", ":tracked.txt") == stagedBefore, "Unrelated partial staging changed.");
        await ActAsync(operations, root, "stage", ["delete.txt"]);
        Assert(!(await GitAsync(root, "ls-files")).Contains("delete.txt") && !File.Exists(Path.Combine(root, "delete.txt")), "Selected deletion was not index-only staged.");
        var bytes = await File.ReadAllBytesAsync(Path.Combine(root, "a[1].txt"));
        await ActAsync(operations, root, "unstage", ["a[1].txt"]);
        Assert(!(await GitAsync(root, "ls-files")).Contains("a[1].txt"), "New file remained staged.");
        Assert((await File.ReadAllBytesAsync(Path.Combine(root, "a[1].txt"))).SequenceEqual(bytes), "Unstage modified working content.");
        await ActAsync(operations, root, "stage", ["tracked.txt"]);
        Assert((await GitAsync(root, "show", ":tracked.txt")).Contains("later edits"), "Whole-file staging did not replace the reviewed partial snapshot.");
        await GitAsync(root, "mv", "rename.txt", "renamed.txt");
        await ActAsync(operations, root, "unstage", ["renamed.txt"]);
        Assert((await GitAsync(root, "ls-files")).Contains("rename.txt"), "Rename source was not restored to the index.");
        Assert(File.Exists(Path.Combine(root, "renamed.txt")) && !File.Exists(Path.Combine(root, "rename.txt")), "Unstaging renamed working files.");
    }

    /// <summary>Exercises first-commit diff and index-only removal without an existing HEAD.</summary>
    private static async Task UnbornIndexAsync()
    {
        var root = Path.Combine(_root, "m2-unborn"); Directory.CreateDirectory(root);
        await GitAsync(root, "init", "--initial-branch=feature/first");
        await GitAsync(root, "config", "user.name", "Fixture"); await GitAsync(root, "config", "user.email", "fixture@example.invalid");
        await File.WriteAllTextAsync(Path.Combine(root, "new.txt"), "first\n");
        var (operations, _) = Services("unborn");
        await ActAsync(operations, root, "stage", ["new.txt"]);
        var identity = await operations.IdentityAsync(root, new(), default);
        Assert((await operations.PreviewAsync(identity, new(), new("new.txt", 'A', ' ', null), true, default)).Text.Contains("first"), "Unborn staged diff failed.");
        await ActAsync(operations, root, "unstage", ["new.txt"]);
        Assert(File.Exists(Path.Combine(root, "new.txt")) && (await GitAsync(root, "ls-files")).Length == 0, "Unborn unstage changed working bytes.");
        await ActAsync(operations, root, "stage", ["new.txt"]);
        await ActAsync(operations, root, "commit", argument: "First reviewed commit");
    }

    /// <summary>Checks exact commit trees, failures without bypass and stale/duplicate operation refusal.</summary>
    private static async Task CommitSafetyAsync()
    {
        var root = await RepositoryAsync("m2-commit"); var (operations, _) = Services("commit");
        await File.WriteAllTextAsync(Path.Combine(root, "tracked.txt"), "reviewed staged\n"); await GitAsync(root, "add", "tracked.txt");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "retained later\n");
        await ActAsync(operations, root, "commit", argument: "Review all staged entries");
        Assert(!(await GitAsync(root, "show", "HEAD:tracked.txt")).Contains("retained later"), "Commit included unstaged edits.");
        Assert((await File.ReadAllTextAsync(Path.Combine(root, "tracked.txt"))).Contains("retained later"), "Commit discarded working edits.");
        var staged = await ActAsync(operations, root, "stage", ["tracked.txt"]);
        await ExpectFailureAsync(() => operations.ExecuteAsync(staged.Plan, new(), staged.Plan.TrustFingerprint, default), "Repeated operation was dispatched.");
        var identity = await operations.IdentityAsync(root, new(), default);
        var stale = await operations.PlanAsync(identity, new(), "commit", [], "stale", "HEAD", "", "", default);
        await File.WriteAllTextAsync(Path.Combine(root, "other.txt"), "outside index\n"); await GitAsync(root, "add", "other.txt");
        await ExpectFailureAsync(() => operations.ExecuteAsync(stale, new(), stale.TrustFingerprint, default), "Stale index approval was accepted.");
        var hooks = Path.Combine(root, ".git", "hooks");
        await File.WriteAllTextAsync(Path.Combine(hooks, "pre-commit"), "#!/bin/sh\nexit 1\n");
        var plan = await operations.PlanAsync(identity, new(), "commit", [], "failing hook", "HEAD", "", "", default);
        var failed = await operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default);
        Assert(failed.State == "FAILED_NO_CHANGE", "Failing hook bypassed or outcome misreported.");
        File.Delete(Path.Combine(hooks, "pre-commit"));
        await GitAsync(root, "config", "commit.gpgsign", "true"); await GitAsync(root, "config", "gpg.program", "missing-signing-fixture");
        plan = await operations.PlanAsync(identity, new(), "commit", [], "signing failure", "HEAD", "", "", default);
        Assert((await operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default)).State == "FAILED_NO_CHANGE", "Signing was bypassed.");
        await GitAsync(root, "config", "--unset", "user.email"); await GitAsync(root, "config", "--unset", "user.name");
        await GitAsync(root, "config", "user.useConfigOnly", "true");
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "commit", [], "missing identity", "HEAD", "", "", default), "Missing identity was silently supplied.");
        var changedRoot = await RepositoryAsync("m2-hook-altered"); var (changedOperations, _) = Services("hook-altered");
        await File.AppendAllTextAsync(Path.Combine(changedRoot, "tracked.txt"), "reviewed\n"); await GitAsync(changedRoot, "add", "tracked.txt");
        await File.WriteAllTextAsync(Path.Combine(changedRoot, "extra.txt"), "hook adds this\n");
        await File.WriteAllTextAsync(Path.Combine(changedRoot, ".git", "hooks", "pre-commit"), "#!/bin/sh\ngit add -- extra.txt\n");
        var changedIdentity = await changedOperations.IdentityAsync(changedRoot, new(), default);
        var changedPlan = await changedOperations.PlanAsync(changedIdentity, new(), "commit", [], "hook changes tree", "HEAD", "", "", default);
        var changedResult = await changedOperations.ExecuteAsync(changedPlan, new(), changedPlan.TrustFingerprint, default);
        Assert(changedResult.State == "REVIEW_REQUIRED" && changedResult.ResultCommit is not null, "Hook-modified committed content was silently accepted.");
        Assert((await GitAsync(changedRoot, "show", "HEAD:extra.txt")).Contains("hook adds this"), "Created commit was reset or amended.");
        var protectedRoot = await RepositoryAsync("m2-protected"); var (protectedOperations, _) = Services("protected");
        await File.AppendAllTextAsync(Path.Combine(protectedRoot, "tracked.txt"), "staged\n"); await GitAsync(protectedRoot, "add", "tracked.txt");
        await GitAsync(protectedRoot, "config", "gitflow.integrationBranch", "trunk");
        var protectedIdentity = await protectedOperations.IdentityAsync(protectedRoot, new(), default);
        var blocked = false;
        try { await protectedOperations.PlanAsync(protectedIdentity, new(), "commit", [], "blocked protected commit", "HEAD", "", "", default); }
        catch (InvalidOperationException exception) when (exception.Message.Contains("protected")) { blocked = true; }
        Assert(blocked, "Configured integration branch was not protected.");
    }

    /// <summary>Creates real local branches/workspaces and refuses dirty switching, occupied branches and collisions.</summary>
    private static async Task BranchWorktreesAsync()
    {
        var root = await RepositoryAsync("m2-branches"); var (operations, _) = Services("branches");
        await ActAsync(operations, root, "branch", argument: "feature/task");
        Assert(await GitAsync(root, "branch", "--show-current") == "trunk", "Creating a branch switched the primary checkout.");
        await File.WriteAllTextAsync(Path.Combine(root, "untracked.txt"), "unfinished\n");
        var identity = await operations.IdentityAsync(root, new(), default);
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "switch", [], "feature/task", "HEAD", "", "", default), "Dirty branch switch succeeded.");
        File.Delete(Path.Combine(root, "untracked.txt"));
        await ActAsync(operations, root, "switch", argument: "feature/task");
        var destination = Path.Combine(_root, "m2 linked café");
        var before = await FingerprintAsync(root);
        await ActAsync(operations, root, "worktree", argument: "feature/workspace", destination: destination);
        Assert(await FingerprintAsync(root) != before, "Worktree registration was not visible.");
        Assert(await GitAsync(root, "branch", "--show-current") == "feature/task", "Worktree creation switched the primary branch.");
        await File.AppendAllTextAsync(Path.Combine(destination, "tracked.txt"), "unfinished\n");
        var adopted = await operations.AdoptAsync(identity, new(), destination, "Existing task", default);
        Assert(adopted.Path == destination && (await File.ReadAllTextAsync(Path.Combine(destination, "tracked.txt"))).Contains("unfinished"), "Adoption lost unfinished state.");
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "worktree", [], "other", "HEAD", destination, "", default), "Destination collision was overwritten.");
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "switch", [], "feature/workspace", "HEAD", "", "", default), "Occupied branch was switched into a second checkout.");
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "worktree", [], "nested", "HEAD", Path.Combine(root, "nested"), "", default), "Nested worktree was permitted.");
        var ignoredRoot = await RepositoryAsync("m2-ignored-collision"); var (ignoredOperations, _) = Services("ignored-collision");
        await GitAsync(ignoredRoot, "checkout", "-b", "feature/target");
        await File.WriteAllTextAsync(Path.Combine(ignoredRoot, "collision.local"), "tracked target content\n");
        await GitAsync(ignoredRoot, "add", "collision.local"); await GitAsync(ignoredRoot, "commit", "-m", "target collision");
        await GitAsync(ignoredRoot, "checkout", "trunk");
        await File.AppendAllTextAsync(Path.Combine(ignoredRoot, ".git", "info", "exclude"), "\ncollision.local\n");
        await File.WriteAllTextAsync(Path.Combine(ignoredRoot, "collision.local"), "preserve ignored local content\n");
        var ignoredIdentity = await ignoredOperations.IdentityAsync(ignoredRoot, new(), default);
        var ignoredPlan = await ignoredOperations.PlanAsync(ignoredIdentity, new(), "switch", [], "feature/target", "HEAD", "", "", default);
        var ignoredResult = await ignoredOperations.ExecuteAsync(ignoredPlan, new(), ignoredPlan.TrustFingerprint, default);
        Assert(ignoredResult.State != "SUCCEEDED" && await File.ReadAllTextAsync(Path.Combine(ignoredRoot, "collision.local")) == "preserve ignored local content\n", "Branch switch overwrote an ignored local file.");
    }

    /// <summary>Verifies shared-instance locks, preserved Git locks, changed trust and old queue refusal.</summary>
    private static async Task CoordinationAsync()
    {
        var root = await RepositoryAsync("m2-coordinate"); var (operations, journal) = Services("coordination");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "changed\n");
        var identity = await operations.IdentityAsync(root, new(), default);
        var plan = await operations.PlanAsync(identity, new(), "stage", ["tracked.txt"], "", "HEAD", "", "", default);
        using (journal.Acquire(identity))
            await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "Competing desktop acquired the same repository.");
        var signal = Path.Combine(_root, "other-process-owned");
        var childStart = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true };
        foreach (var argument in new[] { "--hold-repository", identity.CommonDirectory, Path.Combine(_root, "coordination"), signal }) childStart.ArgumentList.Add(argument);
        using (var child = Process.Start(childStart)!)
        {
            try
            {
                var wait = Stopwatch.StartNew();
                while (!File.Exists(signal) && wait.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(25);
                Assert(File.Exists(signal), "Second-process lock fixture did not initialize.");
                await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "A separate application process bypassed shared ownership.");
            }
            finally
            {
                await child.StandardInput.WriteLineAsync("release"); child.StandardInput.Close();
                if (!child.WaitForExit(5000)) child.Kill(true);
            }
        }
        if (OperatingSystem.IsWindows())
        {
            var shortPath = new StringBuilder(1024);
            Assert(GetShortPathName(root, shortPath, shortPath.Capacity) > 0, "Short-name identity fixture was unavailable.");
            Assert(await operations.IdentityAsync(shortPath.ToString(), new(), default) == identity, "Windows short-name alias produced a separate repository identity.");
        }
        var lockFile = Path.Combine(root, ".git", "index.lock"); await File.WriteAllTextAsync(lockFile, "external owner");
        await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "External Git lock was bypassed.");
        Assert(await File.ReadAllTextAsync(lockFile) == "external owner", "Git lock was removed or replaced."); File.Delete(lockFile);
        await GitAsync(root, "config", "core.hooksPath", Path.Combine(root, "new-hooks"));
        await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "Changed configuration remained trusted.");
        Directory.CreateDirectory(Path.Combine(root, ".git", "gameforge_queue"));
        await File.WriteAllTextAsync(Path.Combine(root, ".git", "gameforge_queue", "configuration.json"), "{}");
        await ExpectFailureAsync(() => operations.PlanAsync(identity, new(), "stage", ["tracked.txt"], "", "HEAD", "", "", default), "Unknown queue writer was ignored.");
    }

    /// <summary>Queries a real Windows short-name alias to verify canonical repository coordination.</summary>
    [DllImport("kernel32.dll", EntryPoint = "GetShortPathNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetShortPathName(string path, StringBuilder shortPath, int capacity);

    /// <summary>Reconciles a lost commit acknowledgement by exact parent/tree and preserves ambiguous workspace state.</summary>
    private static async Task ReconciliationAsync()
    {
        var root = await RepositoryAsync("m2-recovery"); var (operations, journal) = Services("recovery");
        await File.AppendAllTextAsync(Path.Combine(root, "tracked.txt"), "change\n"); await GitAsync(root, "add", "tracked.txt");
        var identity = await operations.IdentityAsync(root, new(), default);
        var plan = await operations.PlanAsync(identity, new(), "commit", [], "lost response", "HEAD", "", "", default);
        await journal.SaveAsync(new(1, plan, "INTENT", "Fixture interruption after dispatch."));
        await GitAsync(root, "commit", "-m", "lost response");
        var actual = await GitAsync(root, "rev-parse", "HEAD");
        var recovered = await operations.ReconcileAsync(identity, new(), default);
        Assert(recovered.Single().State == "SUCCEEDED" && recovered.Single().ResultCommit == actual, "Created commit was not reconciled.");
        await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "Lost response caused a duplicate commit.");
        Assert(await GitAsync(root, "rev-parse", "HEAD") == actual, "Reconciliation changed HEAD.");
        var destination = Path.Combine(_root, "partial-workspace");
        plan = await operations.PlanAsync(identity, new(), "worktree", [], "feature/partial", "HEAD", destination, "", default);
        await journal.SaveAsync(new(1, plan, "INTENT", "Fixture interrupted workspace creation."));
        await GitAsync(root, "branch", "feature/partial"); Directory.CreateDirectory(destination);
        recovered = await operations.ReconcileAsync(identity, new(), default);
        Assert(recovered.Single(value => value.Plan.Identifier == plan.Identifier).State == "REVIEW_REQUIRED", "Partial workspace was treated as safe retry.");
        Assert(Directory.Exists(destination), "Partial workspace was cleaned up.");
        await operations.AcknowledgeAsync(identity, plan.Identifier);
        destination = Path.Combine(_root, "created-lost-response");
        plan = await operations.PlanAsync(identity, new(), "worktree", [], "feature/created", "HEAD", destination, "", default);
        await journal.SaveAsync(new(1, plan, "INTENT", "Fixture lost result persistence after real creation."));
        await GitAsync(root, "worktree", "add", "-b", "feature/created", destination, plan.BaseCommit);
        recovered = await operations.ReconcileAsync(identity, new(), default);
        Assert(recovered.Single(value => value.Plan.Identifier == plan.Identifier).State == "SUCCEEDED", "Already-created worktree was not reconciled.");
        await ExpectFailureAsync(() => operations.ExecuteAsync(plan, new(), plan.TrustFingerprint, default), "Created worktree was blindly replayed.");
    }
}
