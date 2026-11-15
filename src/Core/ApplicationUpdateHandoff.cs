// IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Win32;

namespace GeurtsGameForge.GitFlow;

/// <summary>Persists one approved update without credentials, arbitrary commands or game content.</summary>
public sealed record ApplicationUpdatePlan(int Schema, string Version, string Installer, string Sha256, long Size,
    string InstallationDirectory, string DataDirectory, int ParentIdentifier, long ParentStartedTicks);

/// <summary>Separates installation and restart side effects for disposable-fixture verification.</summary>
public interface IApplicationUpdateHost
{
    string InstallationDirectory { get; }
    /// <summary>Waits for the precise desktop lifetime that authorized the update.</summary>
    Task WaitForParentAsync(ApplicationUpdatePlan plan, CancellationToken cancellationToken);
    /// <summary>Runs the already verified installer and returns its actual exit code.</summary>
    Task<int> InstallAsync(ApplicationUpdatePlan plan, string logPath, CancellationToken cancellationToken);
    /// <summary>Checks installed binary and manifest identities before a restart.</summary>
    void VerifyInstalled(ApplicationUpdatePlan plan);
    /// <summary>Launches the new installed app with the retained profile and receipt.</summary>
    void Restart(ApplicationUpdatePlan plan, string receipt);
}

/// <summary>Stages a detached helper, waits for normal desktop shutdown and uses the existing installer's ownership/recovery guards.</summary>
public static class ApplicationUpdateHandoff
{
    public const string ExecutableName = "GeurtsGameForge.GitFlow.exe";
    public const string ApplicationIdentity = "95CD8609-79BD-4C4C-980C-D4AA06258D17";
    public static string StorageDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeurtsGameForge", "GitFlowUpdates");

    /// <summary>Reads the installer's registered binary directory without creating or changing registry entries.</summary>
    public static string RegisteredInstallation()
    {
        if (!OperatingSystem.IsWindows()) return "";
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\GeurtsGameForge\GitFlowCompanion");
        return key?.GetValue("InstallDir") as string ?? "";
    }

    /// <summary>Reads bounded owned update receipts without contacting GitHub or opening game content.</summary>
    public static string ReadResult(string path)
    {
        path = Path.GetFullPath(path); var stage = Path.GetDirectoryName(path)!;
        if (!SamePath(Path.GetDirectoryName(stage) ?? "", StorageDirectory)) throw new IOException("Unsupported update receipt location.");
        var result = Path.Combine(stage, "result.json"); RepositoryOperations.RejectLinks(result);
        if (!File.Exists(result)) return "Previous update has no result yet. Inspect " + stage;
        if (new FileInfo(result).Length > 65536) throw new IOException("Update receipt is too large.");
        using var document = JsonDocument.Parse(File.ReadAllText(result));
        return document.RootElement.GetProperty("state").GetString() + ": " + document.RootElement.GetProperty("detail").GetString() + "\nUpdate records: " + stage;
    }

    /// <summary>Explains why an extracted build or interrupted installation cannot be updated in place.</summary>
    public static string Eligibility(string applicationDirectory)
    {
        try
        {
            if (!SamePath(RegisteredInstallation(), applicationDirectory)) return "Install this version once using Setup to enable Update and restart. Extracted builds can check for updates, but are not replaced in place.";
            ValidateInstallation(applicationDirectory); return InstallationGuard.ProbeQuiescence();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException) { return DiagnosticLog.Redact(exception.Message); }
    }

    /// <summary>Validates the installer-owned binary folder and refuses repositories, links and app-data destinations.</summary>
    public static string[] ValidateInstallation(string directory)
    {
        if (!Path.IsPathFullyQualified(directory) || directory.Length > 150) throw new IOException("The installed application needs a short absolute binary folder.");
        directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)); RepositoryOperations.RejectLinks(directory);
        for (var current = new DirectoryInfo(directory); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, ".git")) || Directory.Exists(Path.Combine(current.FullName, ".git")) || File.Exists(Path.Combine(current.FullName, "queue.sqlite3"))) throw new IOException("Updates cannot replace files inside a repository or queue directory.");
            if (SamePath(current.FullName, StorageDirectory) || SamePath(current.FullName, InstallationGuard.CoordinationDirectory) || SamePath(current.FullName, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeurtsGameForge", "GitFlow"))) throw new IOException("Application binaries must remain separate from settings, queues and update recovery.");
        }
        var manifest = Path.Combine(directory, "installation.manifest"); RepositoryOperations.RejectLinks(manifest);
        var lines = File.ReadAllLines(manifest);
        if (lines.Length is < 4 or > 4096 || lines[0] != "geurts_gitflow_installation_v1" || lines[1] != ApplicationIdentity) throw new IOException("This folder has no supported GitFlow ownership manifest.");
        GitHubUpdates.ParseVersion(lines[2]);
        var files = lines.Skip(3).Select(line => line.StartsWith("file|", StringComparison.Ordinal) ? line[5..] : throw new IOException("Invalid installation manifest entry.")).ToArray();
        foreach (var name in files)
        {
            if (name.Length == 0 || name.Contains(':') || Path.IsPathRooted(name) || name.Replace('\\', '/').Split('/').Any(part => part is "" or "." or "..") || Path.Combine(directory, name).Length > 259) throw new IOException("Invalid owned installation path.");
            RepositoryOperations.RejectLinks(Path.Combine(directory, name));
        }
        if (files.Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Length || !files.Contains(ExecutableName, StringComparer.OrdinalIgnoreCase)) throw new IOException("The binary ownership manifest is incomplete or duplicated.");
        return files;
    }

    /// <summary>Copies only owned helper dependencies to fresh short storage before the desktop releases its installation lease.</summary>
    public static async Task<string> PrepareAsync(ApplicationUpdateRelease release, string installer, string dataDirectory, string applicationDirectory, CancellationToken cancellationToken)
    {
        var reason = Eligibility(applicationDirectory); if (reason.Length > 0) throw new IOException(reason);
        var files = ValidateInstallation(applicationDirectory); var stage = Path.GetDirectoryName(installer)!;
        if (!SamePath(Path.GetDirectoryName(stage) ?? "", StorageDirectory)) throw new IOException("Update staging must use the owned update storage.");
        RepositoryOperations.RejectLinks(stage); RepositoryOperations.RejectLinks(dataDirectory);
        var helper = Path.Combine(stage, "helper");
        // Preflight all descendants before copying. Never copy arbitrary adjacent settings or repository files.
        var runtimeFiles = files.Where(name => !name.Contains('/') && !name.Contains('\\') && (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name == ExecutableName || name is "GeurtsGameForge.GitFlow.deps.json" or "GeurtsGameForge.GitFlow.runtimeconfig.json")).ToArray();
        if (runtimeFiles.Any(name => Path.Combine(helper, name).Length > 259)) throw new IOException("Update helper paths are too long.");
        Directory.CreateDirectory(helper);
        foreach (var name in runtimeFiles)
        {
            cancellationToken.ThrowIfCancellationRequested(); var source = Path.Combine(applicationDirectory, name);
            await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
            await using var output = new FileStream(Path.Combine(helper, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await input.CopyToAsync(output, cancellationToken);
        }
        using var parent = Process.GetCurrentProcess();
        var plan = new ApplicationUpdatePlan(1, release.Version, installer, release.Sha256, release.Size, Path.GetFullPath(applicationDirectory), Path.GetFullPath(dataDirectory), parent.Id, parent.StartTime.ToUniversalTime().Ticks);
        var path = Path.Combine(stage, "plan.json"); ValidatePlan(plan, path, RegisteredInstallation());
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(plan), cancellationToken);
        return path;
    }

    /// <summary>Launches a windowless independent helper and waits for its readiness; cancellation leaves an explicit abort marker.</summary>
    public static async Task StartAsync(string planPath, CancellationToken cancellationToken)
    {
        var stage = Path.GetDirectoryName(planPath)!; var ready = Path.Combine(stage, "ready");
        var start = new ProcessStartInfo(Path.Combine(stage, "helper", ExecutableName)) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = stage };
        start.ArgumentList.Add("--apply-application-update"); start.ArgumentList.Add(planPath);
        using var process = Process.Start(start) ?? throw new IOException("The update helper could not start. GitFlow remains open.");
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromSeconds(20));
            while (!File.Exists(ready))
            {
                if (process.HasExited) throw new IOException("The update helper refused the handoff. Inspect " + Path.Combine(stage, "result.json"));
                await Task.Delay(100, deadline.Token);
            }
        }
        catch { File.WriteAllText(Path.Combine(stage, "cancel"), "Handoff cancelled; do not install."); throw; }
    }

    /// <summary>Applies one approved plan after its exact parent exits, preserving an honest recovery receipt on every failure.</summary>
    public static async Task<int> ApplyAsync(string planPath, IApplicationUpdateHost host, CancellationToken cancellationToken)
    {
        var stage = Path.GetDirectoryName(Path.GetFullPath(planPath))!;
        try
        {
            RepositoryOperations.RejectLinks(planPath);
            if (host is WindowsApplicationUpdateHost && !SamePath(Path.GetDirectoryName(stage) ?? "", StorageDirectory)) throw new IOException("The update plan is outside owned update storage.");
            var plan = JsonSerializer.Deserialize<ApplicationUpdatePlan>(await File.ReadAllTextAsync(planPath, cancellationToken)) ?? throw new IOException("Update handoff is unreadable.");
            ValidatePlan(plan, planPath, host.InstallationDirectory); VerifyInstaller(plan);
            Result(stage, "Ready", "Waiting for GitFlow to close normally."); File.WriteAllText(Path.Combine(stage, "ready"), "ready");
            await host.WaitForParentAsync(plan, cancellationToken);
            if (File.Exists(Path.Combine(stage, "cancel"))) throw new IOException("The update handoff was cancelled; no installer was run.");
            ValidatePlan(plan, planPath, host.InstallationDirectory); VerifyInstaller(plan);
            Result(stage, "Installing", "GitFlow closed. The existing installer owns replacement and recovery.");
            var code = await host.InstallAsync(plan, Path.Combine(stage, "setup.log"), cancellationToken);
            if (code != 0) throw new IOException("Setup returned exit code " + code + ". No restart was attempted. Preserve this folder and inspect setup.log; do not assume files were rolled back.");
            host.VerifyInstalled(plan);
            Result(stage, "Restart pending", "Installation verified; launching GitFlow with the same data folder. Startup is not yet confirmed.");
            host.Restart(plan, planPath); return 0;
        }
        catch (Exception exception)
        {
            Result(stage, "Failed", DiagnosticLog.Redact(exception.Message)); return 16;
        }
    }

    /// <summary>Accepts only the fixed product, staged installer and registered installation; no arbitrary helper command is accepted.</summary>
    public static void ValidatePlan(ApplicationUpdatePlan plan, string path, string registeredInstallation)
    {
        GitHubUpdates.ParseVersion(plan.Version);
        if (plan.Schema != 1 || plan.ParentIdentifier <= 0 || plan.ParentStartedTicks <= 0 || !SamePath(plan.InstallationDirectory, registeredInstallation) || !Path.IsPathFullyQualified(plan.DataDirectory)) throw new IOException("The update plan does not match this installation.");
        var stage = Path.GetDirectoryName(Path.GetFullPath(path))!;
        if (Path.GetFileName(path) != "plan.json" || !SamePath(Path.GetDirectoryName(plan.Installer) ?? "", stage) || Path.GetFileName(plan.Installer) != $"GeurtsGameForge-GitFlow-{plan.Version}-Setup-win-x64.exe" || plan.Size <= 0 || plan.Size > GitHubUpdates.MaximumInstallerSize || !System.Text.RegularExpressions.Regex.IsMatch(plan.Sha256, "^[A-F0-9]{64}$")) throw new IOException("The staged installer identity is invalid.");
        RepositoryOperations.RejectLinks(stage); RepositoryOperations.RejectLinks(plan.DataDirectory);
        ValidateInstallation(plan.InstallationDirectory);
        if (SamePath(plan.InstallationDirectory, plan.DataDirectory) || plan.InstallationDirectory.StartsWith(Path.TrimEndingDirectorySeparator(plan.DataDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || plan.DataDirectory.StartsWith(Path.TrimEndingDirectorySeparator(plan.InstallationDirectory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new IOException("The settings folder cannot be inside application binaries.");
        var installed = File.ReadAllLines(Path.Combine(plan.InstallationDirectory, "installation.manifest"))[2];
        if (GitHubUpdates.ParseVersion(installed) >= GitHubUpdates.ParseVersion(plan.Version)) throw new IOException("This update would reinstall or downgrade the installed version.");
    }

    /// <summary>Rechecks staged executable bytes immediately before dispatch, so modified or partial files are never run.</summary>
    private static void VerifyInstaller(ApplicationUpdatePlan plan)
    {
        RepositoryOperations.RejectLinks(plan.Installer);
        using var stream = new FileStream(plan.Installer, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (stream.Length != plan.Size || Convert.ToHexString(SHA256.HashData(stream)) != plan.Sha256) throw new IOException("The staged installer changed. Nothing was installed.");
    }

    /// <summary>Marks restart success only after the new version initializes with the retained data directory.</summary>
    public static void ConfirmRestart(string path, string installationDirectory, string dataDirectory, string version)
    {
        var stage = Path.GetDirectoryName(Path.GetFullPath(path))!;
        if (!SamePath(Path.GetDirectoryName(stage) ?? "", StorageDirectory)) throw new IOException("Unsupported update receipt location.");
        RepositoryOperations.RejectLinks(path);
        var plan = JsonSerializer.Deserialize<ApplicationUpdatePlan>(File.ReadAllText(path)) ?? throw new IOException("Update receipt unavailable.");
        if (plan.Version != version || !SamePath(plan.InstallationDirectory, installationDirectory) || !SamePath(plan.DataDirectory, dataDirectory) || File.Exists(Path.Combine(installationDirectory, "installation.pending"))) throw new IOException("Restart does not match its update receipt.");
        ValidateInstallation(installationDirectory);
        if (File.ReadAllLines(Path.Combine(installationDirectory, "installation.manifest"))[2] != version) throw new IOException("Installed version does not match the restarted app.");
        Result(stage, "Complete", "GitFlow " + version + " installed and restarted with the original data folder.");
    }

    /// <summary>Writes a durable local result without credentials; installer partial failures remain available for repair.</summary>
    private static void Result(string stage, string state, string detail) => File.WriteAllText(Path.Combine(stage, "result.json"), JsonSerializer.Serialize(new { state, detail, observedAt = DateTimeOffset.UtcNow }));

    /// <summary>Compares canonical Windows paths without allowing relative or empty locations.</summary>
    private static bool SamePath(string left, string right) => left.Length > 0 && right.Length > 0 && Path.IsPathFullyQualified(left) && Path.IsPathFullyQualified(right) && Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)).Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)), StringComparison.OrdinalIgnoreCase);
}

/// <summary>Uses Windows process lifetimes and the original installer, without stopping queue workers or forcing any application closed.</summary>
public sealed class WindowsApplicationUpdateHost : IApplicationUpdateHost
{
    public string InstallationDirectory => ApplicationUpdateHandoff.RegisteredInstallation();

    /// <summary>Waits for the exact authorizing process to exit; a reused PID or a desktop that stays open aborts the update.</summary>
    public async Task WaitForParentAsync(ApplicationUpdatePlan plan, CancellationToken cancellationToken)
    {
        Process parent;
        try { parent = Process.GetProcessById(plan.ParentIdentifier); } catch (ArgumentException) { return; }
        using (parent)
        {
            if (parent.StartTime.ToUniversalTime().Ticks != plan.ParentStartedTicks) throw new IOException("The authorizing GitFlow process identity changed.");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromMinutes(2));
            await parent.WaitForExitAsync(deadline.Token);
        }
    }

    /// <summary>Runs the verified per-user installer silently; existing installation locks, pending-intent and downgrade guards remain authoritative.</summary>
    public async Task<int> InstallAsync(ApplicationUpdatePlan plan, string logPath, CancellationToken cancellationToken)
    {
        var reason = InstallationGuard.ProbeQuiescence(); if (reason.Length > 0) throw new IOException(reason);
        var start = new ProcessStartInfo(plan.Installer) { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Path.GetDirectoryName(plan.Installer)! };
        foreach (var argument in new[] { "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/SP-", "/DIR=" + plan.InstallationDirectory, "/LOG=" + logPath }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("The verified installer could not start.");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); deadline.CancelAfter(TimeSpan.FromMinutes(15));
        // A timeout never kills an installer or claims rollback; retain its log and partial intent.
        await process.WaitForExitAsync(deadline.Token); return process.ExitCode;
    }

    /// <summary>Requires the installed executable and ownership manifest to agree and no interrupted-install marker to remain.</summary>
    public void VerifyInstalled(ApplicationUpdatePlan plan)
    {
        ApplicationUpdateHandoff.ValidateInstallation(plan.InstallationDirectory);
        var version = FileVersionInfo.GetVersionInfo(Path.Combine(plan.InstallationDirectory, ApplicationUpdateHandoff.ExecutableName));
        if (File.Exists(Path.Combine(plan.InstallationDirectory, "installation.pending")) || File.ReadAllLines(Path.Combine(plan.InstallationDirectory, "installation.manifest"))[2] != plan.Version || $"{version.FileMajorPart}.{version.FileMinorPart}.{version.FileBuildPart}" != plan.Version) throw new IOException("Setup finished but the installed version could not be verified. No restart was attempted.");
    }

    /// <summary>Starts the installed app with its same data directory and a receipt completed by successful initialization.</summary>
    public void Restart(ApplicationUpdatePlan plan, string receipt)
    {
        var start = new ProcessStartInfo(Path.Combine(plan.InstallationDirectory, ApplicationUpdateHandoff.ExecutableName)) { UseShellExecute = false, WorkingDirectory = plan.InstallationDirectory };
        foreach (var argument in new[] { "--data-directory", plan.DataDirectory, "--application-update-receipt", receipt }) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("GitFlow installed, but automatic restart failed. Launch the installed app normally; settings and history remain intact.");
    }
}
