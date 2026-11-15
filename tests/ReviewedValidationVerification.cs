// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using GeurtsGameForge.GitFlow;

internal static partial class Program
{
    /// <summary>Executes one actual assertion on candidate bytes and writes a fresh structured report inside the native sandbox.</summary>
    private static int NativeValidationCheck(string[] arguments)
    {
        var expected = arguments.Length > 2 ? arguments[2] : "Synthetic actual edit";
        var passed = File.ReadAllText(Path.Combine(Environment.CurrentDirectory, "work", "result.txt")).Contains(expected, StringComparison.Ordinal);
        File.WriteAllText(arguments[1], "<TestRun><ResultSummary><Counters total='1' passed='" + (passed ? "1" : "0") + "' failed='" + (passed ? "0" : "1") + "' notExecuted='0'/></ResultSummary></TestRun>");
        Console.WriteLine(passed ? "Actual fixture assertion passed" : "Actual fixture assertion failed"); return passed ? 0 : 7;
    }

    /// <summary>Exercises the production review/validation services against a qualified native CLI with real passing/failing processes and reports.</summary>
    private static async Task<int> VerifyReviewedValidationAsync(string[] arguments)
    {
        if (arguments.Length != 3) { Console.Error.WriteLine("Use --verify-reviewed-validation PROFILE PINNED_CLI. No account/model request or automatic setup."); return 1; }
        _root = Path.Combine(Path.GetTempPath(), "gvr-" + Guid.NewGuid().ToString("N")[..8]); Directory.CreateDirectory(_root);
        try
        {
            var profile = Path.GetFullPath(arguments[1]); var executable = Path.GetFullPath(arguments[2]);
            if (!NativeQualification.IsValid(profile, ReviewWorkflow.ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash)) throw new IOException("Native validation qualification is missing/stale; no command was dispatched.");
            var fixture = await ReviewServicesAsync("native_validation");
            var source = await CaptureReviewSourceAsync(fixture); var first = await PrepareReviewAsync(fixture, source);
            await fixture.Runner.StopAsync(false); fixture.Runner.Dispose();
            fixture.Agent.Store.SaveCodexSettings(new(executable, "gpt-5.2", "low"));
            var log = new DiagnosticLog(Path.Combine(_root, "logs")); var git = new GitClient(log, _root);
            var workflow = new ReviewWorkflow(fixture.Agent.Store, git, fixture.Agent.Operations, fixture.Agent.Journal, fixture.Agent.Scope, new CodexAdapter(profile), new());
            using var runner = new QueueRunner(fixture.Agent.Store, git, fixture.Agent.Operations, fixture.Agent.Journal, new(), log, null, workflow);
            var actual = fixture with { Workflow = workflow, Runner = runner };
            async Task<ValidationEvidence> Validate(IntegrationCandidate candidate, bool fail)
            {
                var readResources = new[] { AppContext.BaseDirectory, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet") };
                var validator = new ValidationProfile("native_fixture_assertion", "1.0.0", "fixture_tests", Environment.ProcessPath!,
                    ["--native-validation-check", "{run}/results.trx", fail ? "deliberately absent sentinel" : "Synthetic actual edit"], ".", [], readResources, "trx", 60, true, true, []);
                var consent = await workflow.ReviewValidationAsync(candidate.Identifier, validator); workflow.ApproveValidation(consent, true);
                await runner.ExecuteReviewAsync(workflow.ApproveOperation(source.TaskIdentifier, "validate", consent.Identifier, true));
                return fixture.Agent.Store.ReviewRecords<ValidationEvidence>("validations", source.TaskIdentifier).Last();
            }
            var passed = await Validate(first, false);
            Assert(passed.State == "Passed" && passed.Passed == 1 && passed.Failed == 0 && passed.ReportIdentity.Length == 64, "Actual native passing report was not recorded: " + passed.Detail);
            var second = await PrepareReviewAsync(actual, source, suffix: "new_policy");
            Assert(fixture.Agent.Store.Task(source.TaskIdentifier).Validation == "Not run", "New candidate inherited a prior green projection.");
            await ExpectFailureAsync(() => workflow.ReviewIntegrationAsync(first.Identifier), "Superseded candidate retained usable approval evidence.");
            var failed = await Validate(second, true);
            Assert(failed.State == "Failed" && failed.Passed == 0 && failed.Failed == 1, "Actual failing native check became a pass or disappeared: " + failed.Detail);
            await ExpectFailureAsync(() => workflow.ReviewIntegrationAsync(second.Identifier), "Failed required native check granted integration.");
            Assert(passed.Directory != failed.Directory && passed.Commit == failed.Commit && passed.Candidate != failed.Candidate, "Fresh report/candidate identities were reused.");
            await runner.StopAsync(false);
            var report = Path.Combine(_root, "reviewed-validation.json");
            await File.WriteAllTextAsync(report, JsonSerializer.Serialize(new { state = "PASSED", passed, failed, fixture = _root, realProviderRequests = 0, productionQueues = false, nativeValidationProcesses = 2 }, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine("PASSED actual reviewed native validation: " + report); return 0;
        }
        catch (Exception exception) { Console.Error.WriteLine(DiagnosticLog.Redact(exception.Message) + "; fixture retained: " + _root); return 1; }
    }
}
