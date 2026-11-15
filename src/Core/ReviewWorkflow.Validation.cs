// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

public sealed partial class ReviewWorkflow
{
    public const string ValidationPolicy = "gitflow-m5-validation-2";

    /// <summary>Provides an honest read-only integrity policy; it does not claim to compile or test software behavior.</summary>
    public static ValidationProfile GitIntegrityProfile() => new("git_candidate_integrity", "1.0.0", "git_integrity", "git", [], ".", [], [], "git_integrity", 60, true, false, ["feature_acceptance", "sensitive_content_review"]);

    /// <summary>Shows a native sandboxed structured command before consent; task instructions cannot create or modify profiles.</summary>
    public async Task<ValidationConsent> ReviewValidationAsync(string candidateIdentifier, ValidationProfile profile, CancellationToken cancellationToken = default)
    {
        var candidate = Record<IntegrationCandidate>("candidates", candidateIdentifier, value => value.Identifier);
        using var gate = journal.Acquire(candidate.Plan.Source.Repository);
        await CheckCandidateAsync(candidate, cancellationToken, profile.WriteDirectories);
        if (string.IsNullOrWhiteSpace(profile.Identifier) || string.IsNullOrWhiteSpace(profile.Version) || profile.TimeoutSeconds is < 1 or > 3600 || profile.Network || profile.Arguments.Length > 64 || profile.EnvironmentPolicy != "minimal_windows_run_home_v2") throw new IOException("Invalid validation policy; network-enabled validators are unsupported and need a separately qualified adapter.");
        if (profile.Kind != "git_integrity")
        {
            var executable = Path.GetFullPath(profile.Executable); RepositoryOperations.RejectLinks(executable);
            if (!File.Exists(executable) || Path.GetExtension(executable).ToLowerInvariant() != ".exe" || profile.Parser is not ("trx" or "nunit" or "compile_exit")) throw new IOException("Choose an installed executable and supported structured report policy.");
            profile = profile with { Executable = executable, ExecutableIdentity = CodexAdapter.Hash(await File.ReadAllBytesAsync(executable, cancellationToken)), WrapperIdentity = ValidationSandbox.WrapperIdentity };
            ScopeDirectory(candidate.Plan.Workspace, profile.WorkingDirectory);
            foreach (var output in profile.WriteDirectories)
            {
                var path = ScopeDirectory(candidate.Plan.Workspace, output);
                if (output == "." || AgentScope.Contains(path, Path.Combine(candidate.Plan.Workspace, ".git"))) throw new IOException("Validation outputs cannot include source root or Git metadata.");
                if ((await ReadAsync(candidate.Plan.Workspace, ["--literal-pathspecs", "ls-files", "--", output], cancellationToken)).Length > 0) throw new IOException("Declared output contains tracked source; generators need a separate candidate/review cycle.");
            }
            foreach (var resource in profile.ReadDirectories) { RepositoryOperations.RejectLinks(Path.GetFullPath(resource)); if (!Directory.Exists(resource)) throw new IOException("Required cached resource unavailable: " + resource); }
        }
        else
        {
            if (profile.Executable != "git" || profile.Arguments.Length != 0 || profile.WriteDirectories.Length != 0 || profile.ReadDirectories.Length != 0 || profile.WorkingDirectory != "." || profile.Parser != "git_integrity" || profile.RequireTests) throw new IOException("Built-in integrity profile cannot be converted into arbitrary commands, writable source scope or software tests.");
            var version = (await ReadAsync(candidate.Plan.Workspace, ["--version"], cancellationToken)).Trim();
            profile = profile with { ExecutableIdentity = version };
        }
        var policy = PolicyIdentity(candidate, profile);
        var consent = new ValidationConsent(Guid.NewGuid().ToString("N"), candidate.Identifier, candidate.Commit, candidate.Tree, profile, policy, ReviewActor, DateTimeOffset.UtcNow);
        return consent;
    }

    /// <summary>Records current exact validation consent; profile changes require a new candidate-bound decision.</summary>
    public void ApproveValidation(ValidationConsent consent, bool confirmed)
    {
        if (!confirmed) throw new IOException("Approve the exact profile, tools, commands, resource/output paths and side effects.");
        var candidate = Record<IntegrationCandidate>("candidates", consent.Candidate, value => value.Identifier);
        if (consent.Commit != candidate.Commit || consent.Tree != candidate.Tree || consent.Policy != PolicyIdentity(candidate, consent.Profile)) throw new IOException("Validation review is stale.");
        if (store.ReviewRecords<ValidationConsent>("validation_consents", candidate.Plan.Source.TaskIdentifier).Any(value => value.Candidate == candidate.Identifier && value.Policy != consent.Policy)) throw new IOException("Required validation policy is already frozen. Changed requirements need a separately versioned candidate/policy review, never an implicit failed-check bypass.");
        store.AppendReview("validation_consents", consent.Identifier, candidate.Plan.Source.TaskIdentifier, consent);
    }

    /// <summary>Hashes the exact immutable candidate/profile/trust contract without storing credentials or environment values.</summary>
    private static string PolicyIdentity(IntegrationCandidate candidate, ValidationProfile profile) => CodexAdapter.Hash(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { candidate.Identifier, candidate.Commit, candidate.Tree, candidate.Trust, SourceTrust = candidate.Plan.Source.Trust, candidate.Plan.Destination, profile, version = ValidationPolicy })));

    /// <summary>Resolves only literal candidate-relative directories; links and traversal never expand execution scope.</summary>
    private static string ScopeDirectory(string workspace, string relative)
    {
        if (Path.IsPathRooted(relative)) throw new IOException("Use candidate-relative paths.");
        var full = Path.GetFullPath(relative, workspace); RepositoryOperations.RejectLinks(full);
        if (!AgentScope.Contains(workspace, full) || full.Length > 200) throw new IOException("Validation path escapes its candidate or lacks generated-path headroom."); return full;
    }

    /// <summary>Requires the frozen candidate's actual files/index/HEAD and trust to remain unchanged; source callbacks cannot switch projects.</summary>
    private async Task CheckCandidateAsync(IntegrationCandidate candidate, CancellationToken cancellationToken, IReadOnlyList<string>? declaredOutputs = null)
    {
        if (candidate.State != "PREPARED") throw new IOException("Candidate is not prepared; inspect conflicts/unknown outcome.");
        if (store.ReviewRecords<IntegrationCandidate>("candidates", candidate.Plan.Source.TaskIdentifier).LastOrDefault()?.Identifier != candidate.Identifier) throw new IOException("Candidate superseded by a later preparation/repair; its validation and approvals are stale.");
        CheckCandidateReservation(candidate.Plan);
        declaredOutputs ??= store.ReviewRecords<ValidationConsent>("validation_consents", candidate.Plan.Source.TaskIdentifier).LastOrDefault(value => value.Candidate == candidate.Identifier)?.Profile.WriteDirectories;
        await CheckSourceAsync(candidate.Plan.Source, cancellationToken);
        var identity = await operations.IdentityAsync(candidate.Plan.Workspace, preferences, cancellationToken);
        var excluded = (declaredOutputs ?? []).Select(path => ScopeDirectory(candidate.Plan.Workspace, path)).ToArray();
        var actual = await scope.SnapshotAsync(candidate.Plan.Workspace, cancellationToken, Path.Combine(candidate.Plan.Workspace, ".gitflow_no_source_writes"), [], excluded);
        var baseline = JsonSerializer.Deserialize<AgentChangeSnapshot>(candidate.Snapshot)!;
        baseline = baseline with { ContentHashes = baseline.ContentHashes.Where(pair => !excluded.Any(output => AgentScope.Contains(output, Path.GetFullPath(pair.Key, candidate.Plan.Workspace)))).ToDictionary(), Metadata = baseline.Metadata?.Where(pair => !excluded.Any(output => AgentScope.Contains(output, Path.GetFullPath(pair.Key, candidate.Plan.Workspace)))).ToDictionary() };
        if (!SameWorkspace(actual, baseline) || actual.Head != candidate.Commit || (await operations.TrustAsync(identity, preferences, cancellationToken)).Fingerprint != candidate.Trust) throw new IOException("Candidate changed; validation and approvals are stale.");
    }

    /// <summary>Runs fixed Git checks or a separately qualified native command, retaining fresh bounded evidence and distinct blocked/failure states.</summary>
    private async Task ValidateCandidateAsync(QueueAttempt attempt, ReviewOperation operation, CancellationToken cancellationToken)
    {
        var consent = Record<ValidationConsent>("validation_consents", operation.Subject, value => value.Identifier);
        var candidate = Record<IntegrationCandidate>("candidates", consent.Candidate, value => value.Identifier);
        await CheckCandidateAsync(candidate, cancellationToken, consent.Profile.WriteDirectories);
        if (candidate.Plan.Source.TaskIdentifier != attempt.TaskIdentifier || consent.Policy != PolicyIdentity(candidate, consent.Profile)) throw new IOException("Validation scope changed.");
        var identifier = Guid.NewGuid().ToString("N"); var directory = Path.Combine(Path.GetDirectoryName(store.DatabasePath)!, "Validation", identifier);
        if (Directory.Exists(directory) || directory.Length + 64 > 259) throw new IOException("Choose a shorter data directory for fresh validation evidence.");
        Directory.CreateDirectory(directory); var start = DateTimeOffset.UtcNow;
        var evidence = new ValidationEvidence(identifier, candidate.Identifier, consent.Identifier, "Running", candidate.Commit, candidate.Tree, consent.Policy, directory, "", "", 0, 0, 0, "Starting exact approved checks", start, Attempt: attempt.Identifier);
        store.AppendReview("validations", identifier, attempt.TaskIdentifier, evidence, attempt); store.ReviewProjection(attempt, validation: "Running");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromSeconds(consent.Profile.TimeoutSeconds));
        var outcome = "Blocked"; var detail = ""; var passed = 0; var failed = 0; var skipped = 0; var report = ""; var tool = "";
        try
        {
            if (consent.Profile.Kind == "git_integrity")
            {
                tool = (await ReadAsync(candidate.Plan.Workspace, ["--version"], deadline.Token)).Trim();
                if (tool != consent.Profile.ExecutableIdentity) throw new IOException("Git tool version changed after validation approval.");
                var checks = new[] { new[] { "diff", "--check", "--no-ext-diff", "--no-textconv", candidate.Plan.Destination.Target, candidate.Commit, "--" }, new[] { "fsck", "--connectivity-only", "--no-reflogs", candidate.Commit } };
                var observed = new List<object>();
                foreach (var command in checks)
                {
                    var result = await git.RunAsync(candidate.Plan.Workspace, preferences, command, deadline.Token, new(SensitiveOutput: true));
                    observed.Add(new { command, result.ExitCode, output = DiagnosticLog.Redact(result.StandardOutput), error = DiagnosticLog.Redact(result.StandardError) });
                    if (result.ExitCode == 0) passed++; else failed++;
                }
                report = Path.Combine(directory, "git-integrity.json");
                await File.WriteAllTextAsync(report, JsonSerializer.Serialize(new { candidate.Commit, candidate.Tree, checks = observed, softwareTestsPerformed = false }, new JsonSerializerOptions { WriteIndented = true }), CancellationToken.None);
                detail = "Git whitespace/connectivity checks only; no software compilation or test execution. Required manual acceptance is separate.";
            }
            else
            {
                var native = await RunNativeValidationAsync(candidate, consent, directory, deadline.Token); tool = native.Tool;
                report = Path.Combine(directory, consent.Profile.Parser == "trx" ? "results.trx" : consent.Profile.Parser == "nunit" ? "results.xml" : "compile-result.json");
                if (consent.Profile.Parser == "compile_exit")
                {
                    if (consent.Profile.RequireTests) throw new IOException("Compile-only cannot satisfy a required-tests policy.");
                    await File.WriteAllTextAsync(report, JsonSerializer.Serialize(new { candidate.Commit, candidate.Tree, native.ExitCode, compileOnly = true }), CancellationToken.None);
                    if (native.ExitCode == 0) passed = 1; else failed = 1;
                }
                else (passed, failed, skipped) = ValidationReports.Parse(report, consent.Profile.Parser, consent.Profile.RequireTests);
                if (native.ExitCode != 0) failed = Math.Max(1, failed);
                detail = native.Detail;
            }
            await CheckCandidateAsync(candidate, CancellationToken.None, consent.Profile.WriteDirectories);
            outcome = failed > 0 || consent.Profile.RequireTests && skipped > 0 ? "Failed" : "Passed";
        }
        catch (OperationCanceledException) { outcome = cancellationToken.IsCancellationRequested ? "Cancelled" : "Failed"; detail = "Validation cancelled/timed out; partial output retained; no success inferred."; }
        catch (TimeoutException exception) { outcome = "Failed"; detail = "Validation command timed out: " + DiagnosticLog.Redact(exception.Message); }
        catch (Exception exception) when (exception is IOException or System.Xml.XmlException or InvalidOperationException) { detail = DiagnosticLog.Redact(exception.Message); outcome = detail.Contains("Candidate changed", StringComparison.Ordinal) ? "Stale" : "Blocked"; }
        if (store.Processes(attempt.Identifier).Any(process => !OwnedChildProcess.IsStopped(process))) throw new IOException("Validation process may survive; retain global recovery capacity.");
        evidence = evidence with { State = outcome, Report = File.Exists(report) ? report : "", ReportIdentity = File.Exists(report) ? CodexAdapter.Hash(await File.ReadAllBytesAsync(report)) : "", Passed = passed, Failed = failed, Skipped = skipped, Detail = detail, EndedAt = DateTimeOffset.UtcNow, ToolVersion = tool };
        store.AppendReview("validations", identifier, attempt.TaskIdentifier, evidence, attempt); TestBoundary?.Invoke("validation_persisted"); store.ReviewProjection(attempt, validation: outcome);
        CompleteReviewStage(attempt, "VALIDATION_" + outcome.ToUpperInvariant(), "Validation " + outcome + ": " + detail, identifier);
    }
}
