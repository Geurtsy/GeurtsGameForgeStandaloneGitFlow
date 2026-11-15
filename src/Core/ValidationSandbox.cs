// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsFolderStructureTechnique.md.
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Shares the exact native command, filesystem, environment and stop contract between validators and their independent verifier.</summary>
internal static class ValidationSandbox
{
    internal const string Profile = "gitflow-validation";
    internal const string Contract = "minimal-read;candidate-read;declared-outputs-write;protected-deny;fresh-run-write-exception;network-off;sanitized-parent-systemdrive;run-temp-home;no-proxy-provider-overrides;fixed-sandboxed-environment-wrapper;win32-literal-argv;bounded-stream-copy;native-default-output;client-frame262144-public65536;named-command;terminate-then-owned-job-stop-v2";
    internal static string WrapperExecutable => Path.Combine(System.Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
    internal static string WrapperIdentity => CodexAdapter.Hash(File.ReadAllBytes(WrapperExecutable));
    internal static string ContractHash => CodexAdapter.Hash(Encoding.UTF8.GetBytes(Contract + ";wrapper-sha256=" + WrapperIdentity));

    /// <summary>Applies one reviewed policy, rejecting linked or overlapping declarations before starting any provider process.</summary>
    internal static void Apply(ProcessStartInfo start, string workspace, string run, IEnumerable<string> outputs, IEnumerable<string> resources, IEnumerable<string> protectedPaths)
    {
        var paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [":minimal"] = "read" };
        foreach (var path in new[] { workspace, run }.Concat(outputs).Concat(resources).Concat(protectedPaths)) RepositoryOperations.RejectLinks(Path.GetFullPath(path));
        paths[Path.GetFullPath(workspace)] = "read";
        foreach (var read in resources) paths[Path.GetFullPath(read)] = "read";
        foreach (var write in outputs)
        {
            var full = Path.GetFullPath(write);
            if (OperationJournal.Canonical(full) == OperationJournal.Canonical(workspace) || !AgentScope.Contains(workspace, full)) throw new IOException("Validation output escapes its candidate or includes its source root.");
            paths[full] = "write";
        }
        foreach (var path in protectedPaths) paths[Path.GetFullPath(path)] = "deny";
        // Only the fresh run is writable below protected evidence storage; no broader cache/database exception exists.
        paths[Path.GetFullPath(run)] = "write";
        var filesystem = "{" + string.Join(',', paths.Select(pair => JsonSerializer.Serialize(pair.Key) + "=" + JsonSerializer.Serialize(pair.Value))) + "}";
        foreach (var setting in new[] { "default_permissions=\"" + Profile + "\"", "permissions." + Profile + "={filesystem=" + filesystem + ",network={enabled=false}}" }) { start.ArgumentList.Add("-c"); start.ArgumentList.Add(setting); }
    }

    /// <summary>Declares exact nonsecret overrides, without accepting task-authored values or copying credential variables.</summary>
    internal static Dictionary<string, string?> EnvironmentFor(string run) => new()
    {
        ["TEMP"] = run, ["TMP"] = run, ["DOTNET_CLI_HOME"] = run,
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1", ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1",
        ["NUGET_PACKAGES"] = null, ["CODEX_HOME"] = null, ["HTTP_PROXY"] = null, ["HTTPS_PROXY"] = null, ["ALL_PROXY"] = null
    };

    /// <summary>Sets the approved environment inside the sandbox, after platform injection, and launches an exact argv without shell interpretation.</summary>
    internal static string[] WrapCommand(string[] command, string cwd, string run)
    {
        static string Literal(string value) => "'" + value.Replace("'", "''") + "'";
        var script = new StringBuilder("$ErrorActionPreference='Stop';");
        foreach (var pair in EnvironmentFor(run)) script.Append("[Environment]::SetEnvironmentVariable(").Append(Literal(pair.Key)).Append(',').Append(pair.Value is null ? "$null" : Literal(pair.Value)).Append(",'Process');");
        script.Append("$p=[Diagnostics.Process]::new();$s=$p.StartInfo;$s.UseShellExecute=$false;$s.CreateNoWindow=$true;$s.RedirectStandardOutput=$true;$s.RedirectStandardError=$true;$s.FileName=").Append(Literal(command[0])).Append(";$s.WorkingDirectory=").Append(Literal(cwd))
            .Append(";$s.Arguments=").Append(Literal(string.Join(' ', command.Skip(1).Select(OwnedChildProcess.Quote))))
            .Append(";[void]$p.Start();$o=$p.StandardOutput.BaseStream.CopyToAsync([Console]::OpenStandardOutput());$e=$p.StandardError.BaseStream.CopyToAsync([Console]::OpenStandardError());$p.WaitForExit();$o.GetAwaiter().GetResult();$e.GetAwaiter().GetResult();exit $p.ExitCode;");
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script.ToString()));
        if (encoded.Length > 28000) throw new IOException("Validation argument set exceeds the Windows environment-wrapper command limit.");
        return [WrapperExecutable, "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", encoded];
    }

    /// <summary>Runs one literal native command; cancellation attempts named termination and always proves the owned server tree stopped.</summary>
    internal static async Task<JsonElement> CommandAsync(AppServerTransport transport, string[] command, string cwd, string run, int timeoutMilliseconds, CancellationToken cancellationToken = default)
    {
        if (command.Length == 0 || command.Length > 65 || command.Any(value => value.Length > 8192 || value.Contains('\0')) || timeoutMilliseconds is < 1 or > 3600000) throw new IOException("Unsupported bounded validation command.");
        var processId = "validation_" + Guid.NewGuid().ToString("N");
        var wrapped = WrapCommand(command, cwd, run);
        try
        {
            var response = await transport.RequestAsync("command/exec", new { command = wrapped, cwd, env = EnvironmentFor(run), permissionProfile = Profile, processId, timeoutMs = timeoutMilliseconds }, cancellationToken,
                timeoutSeconds: Math.Max(20, timeoutMilliseconds / 1000 + 15));
            if (!response.TryGetProperty("exitCode", out var exit) || exit.ValueKind != JsonValueKind.Number || !exit.TryGetInt32(out _) || !response.TryGetProperty("stdout", out var stdout) || stdout.ValueKind != JsonValueKind.String || !response.TryGetProperty("stderr", out var stderr) || stderr.ValueKind != JsonValueKind.String) throw new IOException("Native validation response lacks terminal process/output evidence.");
            return response;
        }
        catch (Exception exception) when (exception is OperationCanceledException or TimeoutException)
        {
            try { using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await transport.RequestAsync("command/exec/terminate", new { processId }, grace.Token, timeoutSeconds: 5); }
            catch (Exception termination) when (termination is IOException or OperationCanceledException or TimeoutException) { /* Acknowledgement is not stop proof; the owned job remains the final boundary. */ }
            await transport.StopAsync();
            throw;
        }
    }
}
