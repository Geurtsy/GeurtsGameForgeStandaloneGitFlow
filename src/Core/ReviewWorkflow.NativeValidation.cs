// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

public sealed partial class ReviewWorkflow
{
    /// <summary>Uses only a separately qualified native command route; a missing sandbox never falls back to host execution.</summary>
    private async Task<(int ExitCode, string Tool, string Detail)> RunNativeValidationAsync(IntegrationCandidate candidate, ValidationConsent consent, string directory, CancellationToken cancellationToken)
    {
        if (!NativeQualification.IsValid(adapter.ProfileDirectory, ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash)) throw new IOException("Validation containment unqualified: the native command/read/network/output/termination policy must pass independent verification. M4's failed network boundary cannot be bypassed by host execution.");
        var profile = consent.Profile;
        if (CodexAdapter.Hash(await File.ReadAllBytesAsync(profile.Executable, cancellationToken)) != profile.ExecutableIdentity) throw new IOException("Validation executable changed after approval.");
        using var profileLease = await adapter.OwnProfileAsync(cancellationToken);
        if (!NativeQualification.IsValid(adapter.ProfileDirectory, ValidationPolicy, CodexAdapter.ExecutableHash, CodexAdapter.SchemaHash) || profile.WrapperIdentity != ValidationSandbox.WrapperIdentity) throw new IOException("Validation qualification or environment wrapper changed while waiting for profile ownership; reverify and renew review.");
        var start = await adapter.StartInfoAsync(store.ReadCodexSettings(), cancellationToken);
        ValidationSandbox.Apply(start, candidate.Plan.Workspace, directory,
            profile.WriteDirectories.Select(path => ScopeDirectory(candidate.Plan.Workspace, path)), profile.ReadDirectories,
            [candidate.Plan.Source.Workspace, candidate.Plan.Source.Repository.CommonDirectory, Path.Combine(candidate.Plan.Workspace, ".git"), Path.GetDirectoryName(store.DatabasePath)!, adapter.ProfileDirectory, journal.CoordinatorDirectory]);
        await using var transport = new AppServerTransport(start);
        await transport.RequestAsync("initialize", new { clientInfo = new { name = "geurts_gitflow_validation", version = "0.6.1" }, capabilities = new { experimentalApi = true } }, cancellationToken);
        await transport.NotifyAsync("initialized", cancellationToken: cancellationToken);
        if (CodexAdapter.Text(await transport.RequestAsync("windowsSandbox/readiness", new { }, cancellationToken), "status") != "ready") throw new IOException("Official Windows validation sandbox is not ready.");
        await adapter.AuditExtensionsAsync(transport, candidate.Plan.Workspace, cancellationToken);
        var command = new[] { profile.Executable }.Concat(profile.Arguments.Select(argument => argument.Replace("{candidate}", candidate.Plan.Workspace, StringComparison.Ordinal).Replace("{run}", directory, StringComparison.Ordinal))).ToArray();
        if (command.Any(argument => argument.Length > 8192 || argument.Contains('\0'))) throw new IOException("Validation argument exceeds its supported boundary.");
        if (profile.Kind.StartsWith("unity", StringComparison.Ordinal)) UnityValidation.Preflight(candidate.Plan.Workspace, profile);
        var response = await ValidationSandbox.CommandAsync(transport, command, ScopeDirectory(candidate.Plan.Workspace, profile.WorkingDirectory), directory, profile.TimeoutSeconds * 1000, cancellationToken);
        var publicOutput = DiagnosticLog.Redact((CodexAdapter.Text(response, "stdout") ?? "") + "\n" + (CodexAdapter.Text(response, "stderr") ?? ""));
        await File.WriteAllTextAsync(Path.Combine(directory, "public-output.txt"), publicOutput, CancellationToken.None);
        if (!response.TryGetProperty("exitCode", out var exit) || !exit.TryGetInt32(out var exitCode)) throw new IOException("Native command lacks terminal evidence; retain recovery barrier.");
        await transport.StopAsync();
        return (exitCode, profile.Executable + " / " + profile.ExecutableIdentity, "Actual native command completed; public output retained. No model account or provider turn used.");
    }
}
