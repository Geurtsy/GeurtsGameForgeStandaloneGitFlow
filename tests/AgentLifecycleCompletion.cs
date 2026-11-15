// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Checks one ownership claim through real Git preparation, then an explicitly consented owned-history continuation preserving actual earlier bytes.</summary>
    private static async Task AgentLifecycleCompletionAsync()
    {
        var fixture = await AgentServicesAsync("lifecycle_complete", "success", prepare: true);
        using (var runner = fixture.Runner)
        {
            Assert(!Directory.Exists(fixture.Workspace), "Review created a workspace before execution consent.");
            runner.Resume();
            await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == "AWAITING_REVIEW", "Same-attempt preparation/turn did not finish: " + runner.Failure, 180);
            await runner.StopAsync(false);
            var first = fixture.Store.Attempts(fixture.Task.Identifier).Single();
            Assert(fixture.Store.AgentRun(first.Identifier)!.PreparedSnapshot.Length > 0 && first.OperationIdentifier == fixture.Task.AgentConsent!.Preparation!.Identifier, "Preparation did not reuse its exact operation ID and durable real baseline.");
            Assert(fixture.Journal.Read(fixture.Task.Repository).Single(record => record.Plan.Identifier == first.OperationIdentifier).State == "SUCCEEDED", "Approved M2 worktree service was not used.");
        }
        var foreign = Draft(fixture.Store, fixture.Task.Repository, "implementation");
        await ExpectFailureAsync(() => fixture.Scope.ReviewAsync(foreign, fixture.Workspace, fixture.Area, []), "Awaiting-review workspace was automatically adopted by another task.");
        var current = fixture.Store.Task(fixture.Task.Identifier);
        current = fixture.Store.ContinueImplementation(current.Identifier, current.RecordVersion);
        Assert(current.State == "DRAFT" && current.AgentConsent is null, "Continuation itself granted execution consent.");
        current = fixture.Store.Amend(current with { ModelOverride = "fixture-second", ReasoningOverride = "low", Instructions = "Continue synthetic work; preserve prior files" }, current.RecordVersion);
        var consent = await fixture.Scope.ReviewAsync(current, fixture.Workspace, fixture.Area, [], preserveRetained: true);
        Assert(consent.Model == "fixture-second" && consent.ContinuationThread == "fixture-thread" && consent.RetainedAttempt is not null, "Per-task model/history ownership was not frozen.");
        current = fixture.Store.ConsentAgent(current.Identifier, current.RecordVersion, consent with { UsageConsent = true }); current = fixture.Store.Submit(current.Identifier, current.RecordVersion);
        var directory = Path.GetDirectoryName(Path.GetDirectoryName(fixture.Store.DatabasePath))!;
        var log = new DiagnosticLog(Path.Combine(directory, "continuation-logs")); var git = new GitClient(log, _root);
        using var continuation = new QueueRunner(fixture.Store, git, fixture.Operations, fixture.Journal, new(), log, new CodexExecutor(fixture.Store, fixture.Adapter, fixture.Scope, fixture.Journal));
        continuation.Resume(); await UntilAsync(() => fixture.Store.Task(current.Identifier).State == "AWAITING_REVIEW", "Owned continuation failed: " + continuation.Failure); await continuation.StopAsync(false);
        Assert(fixture.Store.Attempts(current.Identifier).Count == 2 && File.ReadAllLines(Path.Combine(fixture.Area, "turn-sends.txt")).Length == 2, "Continuation repeated an old turn or created a nested task.");
        var last = fixture.Store.AgentRun(fixture.Store.Attempts(current.Identifier).Last().Identifier)!;
        Assert(last.ProviderOutcome == "completed" && fixture.Store.Task(current.Identifier).Validation == "Not run", "Continuation invented validation/integration success.");
    }
}
