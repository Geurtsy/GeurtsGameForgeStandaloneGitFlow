// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Proves multiple human waits do not block resolution events, and interrupt acknowledgement never invents terminal evidence.</summary>
    private static async Task AgentInterleavingAsync()
    {
        var fixture = await AgentServicesAsync("multiplex", "multiplex");
        using (var runner = fixture.Runner)
        {
            runner.Resume();
            await UntilAsync(() => fixture.Store.AgentApprovals().Count == 2 && fixture.Store.AgentApprovals().Any(value => value.State == "RESOLVED"), "Interleaved pending requests blocked provider resolution.", 120);
            var attempt = fixture.Store.Active()!;
            var resolved = fixture.Store.AgentApprovals().Single(value => value.State == "RESOLVED");
            await ExpectFailureAsync(() => Task.Run(() => fixture.Store.DecideAgentApproval(attempt, resolved.Identifier, resolved.ConnectionIdentifier, resolved.Fingerprint, "accept")), "Provider-resolved request accepted a stale decision.");
            var pending = fixture.Store.AgentApprovals().Single(value => value.State == "PENDING");
            fixture.Store.DecideAgentApproval(attempt, pending.Identifier, pending.ConnectionIdentifier, pending.Fingerprint, "decline");
            await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == "AWAITING_REVIEW", "Second decision did not finish the exact turn.", 120);
            await runner.StopAsync(false);
            var observation = fixture.Store.AgentApprovals().Single(value => value.Identifier == pending.Identifier);
            Assert(observation.Delivery == "SENT_UNACKNOWLEDGED" && observation.ItemOutcome == "completed", "Decision, delivery and native item outcome were conflated.");
            Assert(fixture.Store.AgentRun(attempt.Identifier)!.Usage.Contains("15"), "Actual provider token counters were lost.");
        }
        var uncertain = await AgentServicesAsync("hold_no_terminal", "hold-no-terminal");
        using (var runner = uncertain.Runner)
        {
            runner.Resume(); await UntilAsync(() => uncertain.Store.Attempts().Any(value => uncertain.Store.AgentRun(value.Identifier)?.TurnIdentifier is not null), "Interrupt fixture never acquired turn identity.", 120);
            runner.Cancel(uncertain.Task.Identifier);
            await UntilAsync(() => uncertain.Store.Task(uncertain.Task.Identifier).State == "BLOCKED", "Acknowledged interrupt without terminal evidence was treated as known cancellation.", 120);
            await runner.StopAsync(false);
            var attempt = uncertain.Store.Attempts().Single();
            Assert(uncertain.Store.AgentRun(attempt.Identifier)!.ProviderOutcome == "unknown" && uncertain.Store.Processes(attempt.Identifier).All(OwnedChildProcess.IsStopped), "Process stop was mistaken for a provider terminal outcome.");
        }
    }
}
