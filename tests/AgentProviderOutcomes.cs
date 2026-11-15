// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Distinguishes a public nonterminal provider error from its failed outcome and a completed turn that changed no bytes.</summary>
    private static async Task AgentProviderOutcomesAsync()
    {
        foreach (var mode in new[] { "provider-failed", "nochange" })
        {
            var fixture = await AgentServicesAsync(mode, mode); using var runner = fixture.Runner; runner.Resume();
            var expected = mode == "nochange" ? "AWAITING_REVIEW" : "FAILED";
            await UntilAsync(() => fixture.Store.Task(fixture.Task.Identifier).State == expected, "Provider outcome was guessed from a nonterminal event.", 120);
            await runner.StopAsync(false); var attempts = fixture.Store.Attempts(); var run = fixture.Store.AgentRun(attempts.Single().Identifier)!;
            Assert(run.ProviderOutcome == (mode == "nochange" ? "completed" : "failed") && fixture.Store.Task(fixture.Task.Identifier).Validation == "Not run", "Provider outcome or validation was fabricated.");
            if (mode == "nochange")
            {
                var actual = JsonSerializer.Deserialize<AgentChangeSnapshot>(run.ResultSnapshot)!;
                var before = JsonSerializer.Deserialize<AgentChangeSnapshot>(fixture.Task.AgentConsent!.InitialSnapshot)!;
                Assert(actual.Identity == before.Identity && actual.Changes.Count == 0, "Unchanged completion invented file changes.");
            }
            else Assert(run.Detail.Contains("capacity unavailable") && File.ReadAllLines(Path.Combine(fixture.Area, "turn-sends.txt")).Length == 1, "Provider error lost its actionable detail or retried a turn.");
        }
    }
}
