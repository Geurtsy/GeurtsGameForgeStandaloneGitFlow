// IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow.Desktop;

public sealed partial class MainViewModel
{
    private ApplicationUpdateRelease? _availableUpdate;
    private string _applicationUpdateStatus = "Not checked. Updates run only when you choose them.";
    private string _applicationUpdateNotes = "";
    public string ApplicationVersion => typeof(MainViewModel).Assembly.GetName().Version is { } version ? $"{version.Major}.{version.Minor}.{version.Build}" : "0.0.0";
    public string ApplicationUpdateStatus { get => _applicationUpdateStatus; private set => Set(ref _applicationUpdateStatus, value); }
    public string ApplicationUpdateNotes { get => _applicationUpdateNotes; private set => Set(ref _applicationUpdateNotes, value); }
    public string ApplicationUpdateInstallReason => ApplicationUpdateHandoff.Eligibility(AppContext.BaseDirectory);
    public bool CanInstallApplicationUpdate => CanOperate && _availableUpdate is not null && ApplicationUpdateInstallReason.Length == 0;
    public bool ApplicationUpdateRestartReady { get; private set; }

    /// <summary>Reads only the retained local receipt at startup; never contacts GitHub or starts an update.</summary>
    private void InitializeUpdates()
    {
        if (string.IsNullOrEmpty(_state.ApplicationUpdateReceipt)) return;
        try
        {
            ApplicationUpdateStatus = ApplicationUpdateHandoff.ReadResult(_state.ApplicationUpdateReceipt);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException or KeyNotFoundException) { ApplicationUpdateStatus = "Previous update result could not be read: " + DiagnosticLog.Redact(exception.Message); }
    }

    /// <summary>Checks or installs a private release only through explicit user actions and the shared busy/cancellation boundary.</summary>
    public Task ApplicationUpdateActionAsync(string action) => RunOperationAsync(action == "check" ? "Check app update" : "Update and restart", async cancellationToken =>
    {
        ApplicationUpdateRestartReady = false;
        try
        {
            var directory = ApplicationUpdateHandoff.StorageDirectory;
            using var client = GitHubUpdates.CreateClient(); var updates = new GitHubUpdates(client);
            if (action == "check")
            {
                _availableUpdate = null; ApplicationUpdateNotes = ""; ApplicationUpdateStatus = "Checking the private GitFlow release…";
                var credential = await GitHubUpdateCredentials.ReadAsync(_state.Preferences.GitExecutable, directory, cancellationToken);
                _availableUpdate = await updates.CheckAsync(ApplicationVersion, credential, cancellationToken);
                ApplicationUpdateStatus = _availableUpdate is null ? "You have the latest published stable version (" + ApplicationVersion + ")." : "GitFlow " + _availableUpdate.Version + " is available. Choose Update and restart when you are ready.";
                ApplicationUpdateNotes = _availableUpdate?.Notes ?? "";
            }
            else if (action == "install")
            {
                var release = _availableUpdate ?? throw new IOException("Check for updates first.");
                var reason = ApplicationUpdateInstallReason; if (reason.Length > 0) throw new IOException(reason);
                ApplicationUpdateStatus = "Downloading and verifying GitFlow " + release.Version + "…";
                var credential = await GitHubUpdateCredentials.ReadAsync(_state.Preferences.GitExecutable, directory, cancellationToken);
                var stage = Path.Combine(directory, Guid.NewGuid().ToString("N")[..10]);
                var installer = await updates.DownloadAsync(release, ApplicationVersion, credential, stage, cancellationToken);
                var plan = await ApplicationUpdateHandoff.PrepareAsync(release, installer, StateDirectory, AppContext.BaseDirectory, cancellationToken);
                var updated = _state with { ApplicationUpdateReceipt = plan }; await _store!.SaveAsync(updated, cancellationToken); _state = updated;
                await ApplicationUpdateHandoff.StartAsync(plan, cancellationToken);
                ApplicationUpdateRestartReady = true; ApplicationUpdateStatus = "Update verified. Closing GitFlow normally; it will reopen after installation.";
            }
            else throw new IOException("Unsupported update action.");
        }
        catch (Exception exception)
        {
            _availableUpdate = null; ApplicationUpdateStatus = "Update did not finish: " + DiagnosticLog.Redact(exception.Message); throw;
        }
        finally { Changed(nameof(CanInstallApplicationUpdate)); Changed(nameof(ApplicationUpdateInstallReason)); }
    });

    /// <summary>Confirms restart only after this installed version initializes with its original profile.</summary>
    public void ConfirmApplicationUpdate(string receipt)
    {
        try { ApplicationUpdateHandoff.ConfirmRestart(receipt, AppContext.BaseDirectory, StateDirectory, ApplicationVersion); InitializeUpdates(); }
        catch (Exception exception) { ApplicationUpdateStatus = "Installed app opened, but update verification failed: " + DiagnosticLog.Redact(exception.Message); }
    }
}
