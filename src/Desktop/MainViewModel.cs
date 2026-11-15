// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Coordinates read-only repository inspection, preferences and diagnostic presentation for milestone one.</summary>
public sealed partial class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly StateStore? _store;
    private readonly DiagnosticLog? _diagnostics;
    private readonly GitClient? _git;
    private readonly string? _startupFailure;
    private ApplicationState _state;
    private RepositoryRegistration? _selectedRepository;
    private RepositorySnapshot? _snapshot;
    private bool _isBusy;
    private bool _initialized;
    private string _section = "Overview";
    private string _errorMessage = "";
    private string _activity = "Ready. No repository has been inspected.";
    private string _gitVersion = "Not checked";
    private string _consoleSearch = "";
    private string _consoleLevel = "All";
    private string _consoleText = "";
    private string _gitExecutable;
    private string _timeoutSeconds;
    private string _appearance;
    private CancellationTokenSource? _operationCancellation;
    public ObservableCollection<RepositoryRegistration> Repositories { get; }
    public ObservableCollection<ChangedFile> Changes { get; } = [];
    public ObservableCollection<string> Branches { get; } = [];
    public ObservableCollection<WorktreeObservation> Worktrees { get; } = [];
    public string[] AppearanceOptions { get; } = ["Dark", "Light", "System"];
    public string[] ConsoleLevels { get; } = ["All", "INFO", "NOTICE", "ERROR"];
    public AsyncCommand NavigateCommand { get; }
    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand SaveSettingsCommand { get; }
    public AsyncCommand CancelCommand { get; }
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Restores only desktop-owned state and leaves every repository and queue record untouched.</summary>
    public MainViewModel(StateStore? store, DiagnosticLog? diagnostics, ApplicationState state, string? startupFailure = null,
        OperationJournal? operationJournal = null, string? isolatedConfigurationDirectory = null)
    {
        _store = store; _diagnostics = diagnostics; _state = state; _startupFailure = startupFailure;
        _git = diagnostics is null ? null : new GitClient(diagnostics, isolatedConfigurationDirectory);
        _gitExecutable = state.Preferences.GitExecutable;
        _timeoutSeconds = state.Preferences.OperationTimeoutSeconds.ToString();
        _appearance = state.Preferences.Appearance;
        Repositories = new ObservableCollection<RepositoryRegistration>(state.Repositories);
        _selectedRepository = Repositories.FirstOrDefault(value => value.Identifier == state.SelectedRepositoryIdentifier);
        NavigateCommand = new AsyncCommand(parameter => { Section = parameter?.ToString() ?? "Overview"; return Task.CompletedTask; });
        RefreshCommand = new AsyncCommand(_ => RefreshAsync(), () => CanOperate && SelectedRepository is not null);
        SaveSettingsCommand = new AsyncCommand(_ => SavePreferencesAsync(), () => CanOperate);
        CancelCommand = new AsyncCommand(_ => { _operationCancellation?.Cancel(); return Task.CompletedTask; }, () => IsBusy);
        InitializeGitTools(operationJournal);
        InitializeCodex();
        InitializeUpdates();
        if (diagnostics is not null) diagnostics.Appended += OnDiagnostic;
        UpdateConsole();
        if (startupFailure is not null) ErrorMessage = "Desktop settings are unavailable. " + startupFailure;
    }

    public RepositoryRegistration? SelectedRepository
    {
        get => _selectedRepository;
        set
        {
            if (IsBusy || Equals(value, _selectedRepository)) return;
            Set(ref _selectedRepository, value);
            ClearExistingQueue();
            ClearSnapshot();
            NotifyCommands();
            if (_initialized) _ = SelectRepositoryAsync();
        }
    }
    public bool IsBusy { get => _isBusy; private set { Set(ref _isBusy, value); Changed(nameof(CanOperate)); Changed(nameof(CanRefreshOnlineQueue)); Changed(nameof(CanInstallApplicationUpdate)); NotifyCommands(); NotifyGitTools(); } }
    public bool CanOperate => !IsBusy && _startupFailure is null && _store is not null;
    public string ErrorMessage { get => _errorMessage; private set { Set(ref _errorMessage, value); Changed(nameof(HasError)); } }
    public bool HasError => ErrorMessage.Length > 0;
    public string Activity { get => _activity; private set => Set(ref _activity, value); }
    public string GitVersion { get => _gitVersion; private set => Set(ref _gitVersion, value); }
    public string GitExecutable { get => _gitExecutable; set => Set(ref _gitExecutable, value); }
    public string TimeoutSeconds { get => _timeoutSeconds; set => Set(ref _timeoutSeconds, value); }
    public string Appearance { get => _appearance; set => Set(ref _appearance, value); }
    public string ConsoleSearch { get => _consoleSearch; set { Set(ref _consoleSearch, value); UpdateConsole(); } }
    public string ConsoleLevel { get => _consoleLevel; set { Set(ref _consoleLevel, value); UpdateConsole(); } }
    public string ConsoleText { get => _consoleText; private set => Set(ref _consoleText, value); }
    public string LoggingWarning => _diagnostics?.PersistenceFailure ?? "";
    public string StateDirectory => _store?.DirectoryPath ?? "Unavailable";
    public double ConsoleHeight => _state.Preferences.ConsoleHeight;
    public string Section
    {
        get => _section;
        set
        {
            Set(ref _section, value);
            ConfigureQueueStatusRefresh();
            foreach (var name in new[] { nameof(ShowOverview), nameof(ShowQueue), nameof(ShowChanges), nameof(ShowBranches),
                         nameof(ShowLargeFiles), nameof(ShowSettings), nameof(ShowHelp) }) Changed(name);
        }
    }
    public bool ShowOverview => Section == "Overview";
    public bool ShowQueue => Section == "Work Queue";
    public bool ShowChanges => Section == "Changes";
    public bool ShowBranches => Section == "Branches & Worktrees";
    public bool ShowLargeFiles => Section == "Large File Storage";
    public bool ShowSettings => Section == "Settings";
    public bool ShowHelp => Section == "Help";
    public string RepositoryPath => _selectedRepository?.Path ?? "Register an existing Git repository to begin.";
    public string Branch => _snapshot?.Branch ?? "Not observed";
    public string Commit => _snapshot?.Commit ?? "No commit observed";
    public string DefaultBranch => _snapshot?.DefaultBranch ?? "Not observed";
    public string ObservationTime => _snapshot is null ? "No successful observation" : $"Local observation · {_snapshot.ObservedAt:yyyy-MM-dd HH:mm:ss zzz}";
    public string WorkingTreeSummary => _snapshot is null ? "Unknown" : _snapshot.Changes.Count == 0 ? "Clean" : $"{_snapshot.Changes.Count} changed files";
    public string StagedSummary => _snapshot is null ? "—" : _snapshot.Changes.Count(value => value.IsStaged).ToString();
    public string UntrackedSummary => _snapshot is null ? "—" : _snapshot.Changes.Count(value => value.IsUntracked).ToString();
    public string ConflictSummary => _snapshot is null ? "—" : _snapshot.Changes.Count(value => value.IsConflict).ToString();
    public string QueueSummary => WaitingSummary + "\n" + QueueLastChecked + (QueueNotice.Length == 0 ? "" : "\n" + QueueNotice);
    public string InspectionWarning => _snapshot?.InspectionWarning ?? "";
    public string TrackingSummary => _snapshot is null ? "Not observed" : _snapshot.Ahead is null
        ? "Upstream comparison unavailable. No tracking branch was observed."
        : $"Ahead {_snapshot.Ahead} · behind {_snapshot.Behind} (cached upstream; remote freshness unknown)";
    public string RecentActivity => string.Join(Environment.NewLine, FilteredEvents().TakeLast(5).Select(value => value.Display));

    /// <summary>Checks the local Git installation and reconciles the selected registration without network activity.</summary>
    public Task InitializeAsync()
    {
        _initialized = true;
        return RunOperationAsync("Startup", async cancellationToken =>
        {
            GitVersion = await _git!.VersionAsync(_state.Preferences, cancellationToken);
            if (SelectedRepository is not null) await InspectSelectedAsync(cancellationToken);
            else Activity = "Ready. Register an existing Git repository; Unity is not required.";
        });
    }

    /// <summary>Registers an existing checkout after Git resolves it, then persists it before observation.</summary>
    public Task RegisterRepositoryAsync(string directory) => RunOperationAsync("Register repository", async cancellationToken =>
    {
        var root = await _git!.ResolveRepositoryAsync(directory, _state.Preferences, cancellationToken);
        var comparer = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var registration = Repositories.FirstOrDefault(value => string.Equals(value.Path, root, comparer))
            ?? new RepositoryRegistration(Guid.NewGuid().ToString("N"), Path.GetFileName(root), root);
        var repositories = _state.Repositories.ToList();
        if (!repositories.Any(value => value.Identifier == registration.Identifier)) repositories.Add(registration);
        var updated = _state with { Repositories = repositories, SelectedRepositoryIdentifier = registration.Identifier };
        await _store!.SaveAsync(updated, cancellationToken);
        _state = updated;
        if (!Repositories.Contains(registration)) Repositories.Add(registration);
        _selectedRepository = registration;
        ClearExistingQueue();
        Changed(nameof(SelectedRepository));
        ClearSnapshot();
        await InspectSelectedAsync(cancellationToken);
    });

    /// <summary>Refreshes only the selected checkout and retains a dated prior observation on failure.</summary>
    public Task RefreshAsync() => RunOperationAsync("Refresh", InspectSelectedAsync);

    /// <summary>Validates draft preferences and Git compatibility before atomically saving the new settings.</summary>
    public Task SavePreferencesAsync() => RunOperationAsync("Save settings", async cancellationToken =>
    {
        if (!int.TryParse(TimeoutSeconds, out var seconds)) throw new InvalidDataException("Enter a timeout in whole seconds.");
        var preferences = _state.Preferences with { GitExecutable = GitExecutable.Trim(), OperationTimeoutSeconds = seconds, Appearance = Appearance };
        preferences.Validate();
        var version = await _git!.VersionAsync(preferences, cancellationToken);
        var updated = _state with { Preferences = preferences };
        await _store!.SaveAsync(updated, cancellationToken);
        _state = updated;
        GitVersion = version;
        InvalidateGitTools();
        ApplyAppearance();
        Activity = "Settings saved. No queue, package update or Codex task was started.";
    });

    /// <summary>Saves only supported window dimensions without overwriting in-progress preference edits.</summary>
    public Task SaveLayoutAsync(double consoleHeight, double width, double height) => RunOperationAsync("Save layout", async cancellationToken =>
    {
        var updated = _state with { Preferences = _state.Preferences with
        {
            ConsoleHeight = Math.Clamp(consoleHeight, 100, 600), WindowWidth = Math.Clamp(width, 900, 7680), WindowHeight = Math.Clamp(height, 600, 4320)
        } };
        await _store!.SaveAsync(updated, cancellationToken);
        _state = updated;
    });

    /// <summary>Applies the selected desktop appearance through Avalonia's supported theme setting.</summary>
    public void ApplyAppearance()
    {
        if (Application.Current is not null)
            Application.Current.RequestedThemeVariant = _state.Preferences.Appearance switch
            {
                "Light" => ThemeVariant.Light, "System" => ThemeVariant.Default, _ => ThemeVariant.Dark
            };
    }

    /// <summary>Returns the exact bounded redacted console selection for copy and export.</summary>
    public IReadOnlyList<DiagnosticEvent> FilteredEvents() => (_diagnostics?.Recent() ?? [])
        .Where(value => (SelectedRepository is null || value.Repository is null || string.Equals(value.Repository, SelectedRepository.Path, StringComparison.OrdinalIgnoreCase)) &&
            (ConsoleLevel == "All" || value.Level == ConsoleLevel) &&
            value.Display.Contains(ConsoleSearch, StringComparison.OrdinalIgnoreCase)).ToArray();

    /// <summary>Reports a desktop file-picker or clipboard failure through the same visible diagnostic boundary.</summary>
    public void ReportFailure(Exception exception)
    {
        ErrorMessage = DiagnosticLog.Redact(exception.Message);
        _diagnostics?.Write("ERROR", "Desktop action", ErrorMessage);
    }

    /// <summary>Persists selection and explicitly reconciles its actual current checkout.</summary>
    private Task SelectRepositoryAsync() => RunOperationAsync("Select repository", async cancellationToken =>
    {
        var updated = _state with { SelectedRepositoryIdentifier = SelectedRepository?.Identifier };
        await _store!.SaveAsync(updated, cancellationToken);
        _state = updated;
        await InspectSelectedAsync(cancellationToken);
    });

    /// <summary>Publishes a complete successful observation as one snapshot, avoiding partially refreshed facts.</summary>
    private async Task InspectSelectedAsync(CancellationToken cancellationToken)
    {
        if (SelectedRepository is null) return;
        var snapshot = await _git!.InspectAsync(SelectedRepository, _state.Preferences, cancellationToken);
        _snapshot = snapshot;
        PopulateChanges();
        Branches.Clear(); foreach (var value in snapshot.Branches) Branches.Add(value);
        Worktrees.Clear(); foreach (var value in snapshot.Worktrees) Worktrees.Add(value);
        UpdateOperationHistory();
        NotifySnapshot();
        await InspectExistingQueueAsync(cancellationToken);
        Activity = "Inspection complete. Remote state has not been refreshed.";
    }

    /// <summary>Serializes user actions and catches failures without replacing persisted state or claiming success.</summary>
    private async Task RunOperationAsync(string operation, Func<CancellationToken, Task> execute)
    {
        if (IsBusy) return;
        if (!CanOperate) { ErrorMessage = _startupFailure ?? "Desktop settings are unavailable."; return; }
        IsBusy = true;
        ErrorMessage = "";
        Activity = operation + "…";
        using var cancellation = new CancellationTokenSource();
        _operationCancellation = cancellation;
        try
        {
            await execute(cancellation.Token);
            _diagnostics?.Write("INFO", operation, "Completed.", SelectedRepository?.Path);
        }
        catch (OperationCanceledException)
        {
            Activity = "Cancelled. A write may already have completed; inspect actual Git state and operation history before retrying.";
            _diagnostics?.Write("NOTICE", operation, Activity, SelectedRepository?.Path);
        }
        catch (Exception exception)
        {
            ErrorMessage = DiagnosticLog.Redact(exception.Message);
            Activity = "Operation failed. Preserve existing records; correct the reported cause and retry explicitly.";
            _diagnostics?.Write("ERROR", operation, ErrorMessage, SelectedRepository?.Path);
        }
        finally { _operationCancellation = null; IsBusy = false; }
    }

    /// <summary>Clears facts when switching repositories so the prior checkout is never shown under a new name.</summary>
    private void ClearSnapshot()
    {
        _snapshot = null;
        InvalidateGitTools();
        Changes.Clear(); Branches.Clear(); Worktrees.Clear();
        NotifySnapshot();
    }

    /// <summary>Notifies every projection that depends on the completed Git observation.</summary>
    private void NotifySnapshot()
    {
        foreach (var name in new[] { nameof(RepositoryPath), nameof(Branch), nameof(Commit), nameof(DefaultBranch), nameof(ObservationTime),
                     nameof(WorkingTreeSummary), nameof(StagedSummary), nameof(UntrackedSummary), nameof(ConflictSummary),
                     nameof(QueueSummary), nameof(TrackingSummary), nameof(InspectionWarning) }) Changed(name);
    }

    /// <summary>Marshals background command diagnostics to Avalonia's UI thread.</summary>
    private void OnDiagnostic(DiagnosticEvent value)
    {
        if (Dispatcher.UIThread.CheckAccess()) UpdateConsole();
        else Dispatcher.UIThread.Post(UpdateConsole);
    }

    /// <summary>Rebuilds only bounded console text while durable original chunks remain available offline.</summary>
    private void UpdateConsole()
    {
        var text = string.Join(Environment.NewLine, FilteredEvents().TakeLast(100).Select(value => value.Display));
        ConsoleText = text.Length > 200000 ? "[Earlier display text omitted; export filtered history for more.]\n" + text[^200000..] : text;
        Changed(nameof(RecentActivity)); Changed(nameof(LoggingWarning));
    }

    /// <summary>Refreshes action availability after selection, initialization or busy-state changes.</summary>
    private void NotifyCommands()
    {
        RefreshCommand.Refresh(); SaveSettingsCommand.Refresh(); CancelCommand.Refresh();
    }

    /// <summary>Updates a bound field without redundant change events.</summary>
    private void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value; Changed(propertyName);
    }

    /// <summary>Raises an explicit property notification for derived view state.</summary>
    private void Changed([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>Cancels this window's read operations and releases its diagnostic subscription.</summary>
    public void Dispose()
    {
        _queueStatusTimer?.Stop();
        if (_queueStatusTimer is not null) _queueStatusTimer.Tick -= QueueStatusTick;
        _operationCancellation?.Cancel();
        if (_diagnostics is not null) _diagnostics.Appended -= OnDiagnostic;
    }
}
