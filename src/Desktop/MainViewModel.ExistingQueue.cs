// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.ObjectModel;
using Avalonia.Threading;

namespace GeurtsGameForge.GitFlow.Desktop;

public sealed partial class MainViewModel
{
    private ExistingQueueSnapshot? _existingQueue;
    private ExistingQueueRequest? _selectedExistingQueueRow;
    private string _existingQueueStatus = "Select a repository to discover its existing queue.";
    private string _existingQueueSearch = "", _existingQueueFilter = "All", _existingQueueRemote = "";
    private int _existingQueuePage, _existingQueueGeneration;
    private int _existingHistoryPage;
    private string _existingHistory = "Read selected control history explicitly. Original history remains with its publisher.";
    private DispatcherTimer? _queueStatusTimer;
    private bool _liveQueueStatus;
    private QueueRuntimeStatus? _runtimeStatus;
    private string _queueReadWarning = "";
    private ExistingQueueRequest? _selectedWaitingRequest;
    public ObservableCollection<ExistingQueueRequest> ExistingQueueRows { get; } = [];
    public ObservableCollection<ExistingQueueRequest> QueuedRequests { get; } = [];
    public ObservableCollection<QueueValidationStatus> ValidationChecks { get; } = [];
    public ObservableCollection<QueueProcessStatus> ProcessorChildren { get; } = [];
    public string PublisherStatus => (_runtimeStatus?.Publisher ?? "Publisher not checked for this repository.") + "\n" + (_existingQueue is null ? "Lease/queue advertisement not checked." : _existingQueue.Owner + $"\nLease/queue observation {_existingQueue.ObservedAt:yyyy-MM-dd HH:mm:ss zzz} · {_existingQueue.Scope}");
    public string ProcessorStatus => _runtimeStatus is { } runtime ? runtime.Display(_existingQueue?.Requests ?? []) + "\nQueue record state: " + (_existingQueue?.Requests.FirstOrDefault(value => value.Identifier == runtime.Request)?.State ?? "not available in this observation") : "Processor not checked.";
    public string QueuedSummary => (_existingQueue is null ? "Queued requests not checked." : $"{QueuedRequests.Count} queued requests · submission order where timestamps are available · {_existingQueue.Scope}\nObserved {_existingQueue.ObservedAt:yyyy-MM-dd HH:mm:ss zzz}\n" + (_runtimeStatus?.Working == true ? "The processor's current request is shown above and excluded from this waiting list; original task states remain unchanged." : "Process activity is separate from recorded request state; unavailable/stale status does not certify an empty queue.")) + "\n" + _queueReadWarning;
    public string ValidationSummary => ValidationChecks.Count == 0 ? "No readable check invocation for the processor's recorded request. An unknown check is not assumed passed or running." : "Latest recorded invocation per configured check. Current activity requires matching owner phase, PID lifetime, candidate and invocation timing. Source evidence remains authoritative.";
    public bool CanRefreshOnlineQueue => CanOperate && ExistingQueueRemote.Length > 0;
    public string QueueActivity
    {
        get
        {
            if (_runtimeStatus is not { } runtime) return "Current work has not been checked.";
            if (!runtime.Running) return runtime.Process.State == "Not running" ? "The last recorded queue worker is no longer running. Refresh to check again." : "Current work could not be confirmed. See troubleshooting for the last recorded status.";
            var activity = runtime.ReportedState switch
            {
                "preparing" => "Getting a task ready", "validating" => "Checking a task", "repairing" => "Fixing an issue",
                "publishing" => "Applying changes", "idle" => "Queue worker is running; no task is currently reported",
                _ => "Queue worker is running; reported status: " + runtime.ReportedState
            };
            if (!runtime.Working) return activity;
            var title = _existingQueue?.Requests.FirstOrDefault(value => value.Identifier == runtime.Request)?.Title ?? "Task title unavailable";
            return activity + ": " + title + (runtime.Phase.Length == 0 ? "" : "\nStep: " + (runtime.Phase switch { "review" => "Reviewing a proposed fix", "proposal" => "Preparing a proposed fix", _ => runtime.Phase.Replace('_', ' ') }));
        }
    }
    public string WaitingSummary => _existingQueue is null ? "Waiting tasks have not been checked." : QueuedRequests.Count == 0 ? "No waiting tasks in this snapshot." : $"{QueuedRequests.Count} task(s) waiting. Tasks with unmet dependencies may wait longer.";
    public string QueueLastChecked => _existingQueue is null ? "Refresh to read the queue." : $"Queue checked {_existingQueue.ObservedAt.ToLocalTime():d MMM, HH:mm:ss} · {(_existingQueue.Scope.StartsWith("local") ? "Saved local view; online changes may be missing" : "Online snapshot")}";
    public string CurrentWorkUpdated => _runtimeStatus?.UpdatedAt is { } time ? $"Worker status saved {time.ToLocalTime():d MMM, HH:mm:ss}. This is a snapshot; refresh to check for changes." : "No saved worker update time is available.";
    public bool HasQueueNotice => QueueNotice.Length > 0;
    public string QueueNotice => _queueReadWarning.Length > 0 ? "Refresh failed. The task list below may be out of date; it does not confirm an empty queue." : (_existingQueue?.Findings.Length ?? 0) > 0 || (_runtimeStatus?.Findings.Length ?? 0) > 0 ? "Some queue information is missing or needs attention. Open troubleshooting for details." : "";
    public string CheckSummary => ValidationChecks.Count == 0 ? "No check results are available for the last reported task." : _runtimeStatus?.ReportedState == "validating" && !ValidationChecks.Any(value => value.Current) ? "The worker reports checking a task, but the exact current check could not be confirmed. Saved results are shown below." : "Checks for the last reported task. Saved results do not mean a check is still running.";
    public bool LiveQueueStatus
    {
        get => _liveQueueStatus;
        set { Set(ref _liveQueueStatus, value); ConfigureQueueStatusRefresh(); }
    }
    public ExistingQueueRequest? SelectedWaitingRequest { get => _selectedWaitingRequest; set { Set(ref _selectedWaitingRequest, value); if (value is not null) SelectedExistingQueueRow = value; } }
    public ObservableCollection<string> ExistingQueueRemotes { get; } = [];
    public ObservableCollection<string> ExistingQueueFilters { get; } = ["All"];
    public string[] FriendlyQueueFilters => ExistingQueueFilters.Select(ExistingQueueRequest.StatusLabel).ToArray();
    public string FriendlyQueueFilter { get => ExistingQueueRequest.StatusLabel(ExistingQueueFilter); set { if (value is not null) ExistingQueueFilter = ExistingQueueFilters.FirstOrDefault(state => ExistingQueueRequest.StatusLabel(state) == value) ?? "All"; } }
    public string ExistingQueueStatus { get => _existingQueueStatus; private set => Set(ref _existingQueueStatus, value); }
    public string ExistingQueueSearch { get => _existingQueueSearch; set { Set(ref _existingQueueSearch, value); _existingQueuePage = 0; PopulateExistingQueue(); } }
    public string ExistingQueueFilter { get => _existingQueueFilter; set { Set(ref _existingQueueFilter, value); Changed(nameof(FriendlyQueueFilter)); _existingQueuePage = 0; PopulateExistingQueue(); } }
    public string ExistingQueueRemote { get => _existingQueueRemote; set { Set(ref _existingQueueRemote, value); Changed(nameof(CanRefreshOnlineQueue)); } }
    public string ExistingQueuePageSummary => _existingQueue is null ? "No task list available yet." : $"Newest first · Page {_existingQueuePage + 1} · {ExistingQueueRows.Count} shown · {FilteredExistingQueue().Length} matching of {_existingQueue.Requests.Length} tasks";
    public string ExistingQueueDetails => _selectedExistingQueueRow is null ? "Select an existing request to inspect its reported result and retained attempt/receipt metadata." : _selectedExistingQueueRow.Display + "\n" + _selectedExistingQueueRow.Details + "\n" + _existingHistory;
    public ExistingQueueRequest? SelectedExistingQueueRow { get => _selectedExistingQueueRow; set { Set(ref _selectedExistingQueueRow, value); _existingHistoryPage = 0; _existingHistory = "Read selected control history explicitly."; Changed(nameof(ExistingQueueDetails)); } }

    /// <summary>Clears external observations immediately when changing repositories; an old asynchronous result cannot replace the new selection.</summary>
    private void ClearExistingQueue()
    {
        _existingQueueGeneration++; _existingQueue = null; _existingQueuePage = 0;
        _runtimeStatus = null; _queueReadWarning = "";
        InvalidatePublisher();
        ExistingQueueRows.Clear(); ExistingQueueRemotes.Clear(); ExistingQueueFilters.Clear(); ExistingQueueFilters.Add("All");
        QueuedRequests.Clear(); ValidationChecks.Clear(); ProcessorChildren.Clear(); NotifyQueueStatus();
        _existingQueueFilter = "All"; _existingQueueSearch = ""; ExistingQueueRemote = ""; SelectedExistingQueueRow = null;
        ExistingQueueStatus = "Existing queue not checked for this repository.";
        Changed(nameof(ExistingQueueSearch)); Changed(nameof(ExistingQueueFilter)); Changed(nameof(FriendlyQueueFilters)); Changed(nameof(FriendlyQueueFilter)); Changed(nameof(ExistingQueuePageSummary));
        Changed(nameof(QueueSummary));
    }

    /// <summary>Discovers cached requests during repository inspection and supports explicit read-only remote observation.</summary>
    private async Task InspectExistingQueueAsync(CancellationToken cancellationToken, bool remote = false)
    {
        if (_git is null || SelectedRepository is null) return;
        var repository = SelectedRepository.Path; var generation = ++_existingQueueGeneration;
        var selectedRemote = ExistingQueueRemote;
        ExistingQueueStatus = remote ? "Reading selected remote queue; existing publisher remains in control…" : "Discovering existing repository queue from local Git metadata…";
        try
        {
            if (_snapshot is { } local && local.Root == repository)
            {
                var runtime = await Task.Run(() => QueueRuntimeReader.Read(local.CommonDirectory), cancellationToken);
                if (generation != _existingQueueGeneration || SelectedRepository?.Path != repository) return;
                ApplyQueueRuntime(runtime);
            }
            if (remote && string.IsNullOrEmpty(selectedRemote)) throw new InvalidOperationException("Select a remote to observe.");
            var snapshot = await new ExistingWorkQueue(_git).ReadAsync(repository, _state.Preferences, cancellationToken, remote ? selectedRemote : null);
            if (generation != _existingQueueGeneration || SelectedRepository?.Path != repository) return;
            var selected = SelectedExistingQueueRow;
            _existingQueue = snapshot;
            _queueReadWarning = "";
            ExistingQueueRemotes.Clear(); foreach (var name in snapshot.Remotes) ExistingQueueRemotes.Add(name);
            ExistingQueueRemote = snapshot.Remotes.Contains(selectedRemote) ? selectedRemote : snapshot.Remotes.Contains(snapshot.Runtime?.Remote) ? snapshot.Runtime!.Remote : snapshot.Remotes.Contains("origin") ? "origin" : snapshot.Remotes.FirstOrDefault() ?? "";
            var filter = _existingQueueFilter;
            ExistingQueueFilters.Clear(); ExistingQueueFilters.Add("All");
            foreach (var state in snapshot.Requests.Select(value => value.State).Distinct().Order()) ExistingQueueFilters.Add(state);
            _existingQueueFilter = ExistingQueueFilters.Contains(filter) ? filter : "All"; Changed(nameof(ExistingQueueFilter)); Changed(nameof(FriendlyQueueFilters)); Changed(nameof(FriendlyQueueFilter));
            ExistingQueueStatus = snapshot.Summary;
            ApplyQueueRuntime(snapshot.Runtime);
            Changed(nameof(QueueSummary));
            PopulateExistingQueue();
            SelectedExistingQueueRow = snapshot.Requests.FirstOrDefault(value => value.Identifier == selected?.Identifier && value.ControlCommit == selected.ControlCommit);
        }
        catch (OperationCanceledException) { if (generation == _existingQueueGeneration) ExistingQueueStatus = "Queue observation cancelled. Prior rows, if any, remain dated; current queue unknown."; throw; }
        catch (Exception exception)
        {
            if (generation == _existingQueueGeneration)
            {
                _queueReadWarning = "Queue refresh unavailable. Displayed requests, if any, belong to the dated prior observation; publisher/processor metadata is read separately.";
                ExistingQueueStatus = "Existing queue unavailable: " + DiagnosticLog.Redact(exception.Message) + $"\nPrior observation: {_existingQueue?.ObservedAt.ToString("O") ?? "none"}; prior rows, if any, remain dated. This is not a confirmed empty queue.";
                NotifyQueueStatus();
            }
        }
    }

    /// <summary>Filters and orders all observed tasks newest first before paging; missing dates sort last without changing dispatch.</summary>
    private ExistingQueueRequest[] FilteredExistingQueue() => (_existingQueue?.Requests ?? []).Where(value =>
        (ExistingQueueFilter == "All" || value.State == ExistingQueueFilter) && (value.Identifier.Contains(ExistingQueueSearch, StringComparison.OrdinalIgnoreCase) || value.Title.Contains(ExistingQueueSearch, StringComparison.OrdinalIgnoreCase)))
        .OrderByDescending(value => value.SubmittedAt ?? DateTimeOffset.MinValue)
        .ThenBy(value => value.Identifier, StringComparer.Ordinal).ThenBy(value => value.ControlCommit, StringComparer.Ordinal).ToArray();

    /// <summary>Clamps pagination after filtering or refresh and preserves explicit coverage for historical/completed records.</summary>
    private void PopulateExistingQueue()
    {
        var values = FilteredExistingQueue(); _existingQueuePage = Math.Clamp(_existingQueuePage, 0, Math.Max(0, (values.Length - 1) / 100));
        ExistingQueueRows.Clear(); foreach (var value in values.Skip(_existingQueuePage * 100).Take(100)) ExistingQueueRows.Add(value);
        Changed(nameof(ExistingQueuePageSummary));
    }

    /// <summary>Routes explicit observation/page actions through the existing cancellation and busy boundary.</summary>
    public Task ExistingQueueActionAsync(string action) => RunOperationAsync("Existing queue " + action, async cancellationToken =>
    {
        if (await HandlePublisherActionAsync(action, cancellationToken)) return;
        if (action is "history" or "history_next" or "history_previous")
        {
            if (action == "history_next") _existingHistoryPage++;
            if (action == "history_previous") _existingHistoryPage = Math.Max(0, _existingHistoryPage - 1);
            _existingHistory = await new ExistingWorkQueue(_git!).HistoryAsync(_existingQueue ?? throw new IOException("Observe the queue first."), SelectedExistingQueueRow ?? throw new IOException("Select an existing request."), _existingHistoryPage, _state.Preferences, cancellationToken);
            Changed(nameof(ExistingQueueDetails)); return;
        }
        if (action == "next") { _existingQueuePage++; PopulateExistingQueue(); }
        else if (action == "previous") { _existingQueuePage--; PopulateExistingQueue(); }
        else await InspectExistingQueueAsync(cancellationToken, action == "remote");
    });

    /// <summary>Updates independent publisher/processor/waiting views without hiding them behind history filters or pagination.</summary>
    private void NotifyQueueStatus()
    {
        foreach (var name in new[] { nameof(PublisherStatus), nameof(ProcessorStatus), nameof(QueuedSummary), nameof(ValidationSummary), nameof(QueueActivity), nameof(WaitingSummary), nameof(QueueLastChecked), nameof(CurrentWorkUpdated), nameof(QueueNotice), nameof(HasQueueNotice), nameof(CheckSummary), nameof(QueueSummary) }) Changed(name);
    }

    /// <summary>Keeps readable publisher/processor status independent of failed remote access and history filters.</summary>
    private void ApplyQueueRuntime(QueueRuntimeStatus? runtime)
    {
        _runtimeStatus = runtime;
        QueuedRequests.Clear();
        foreach (var row in (_existingQueue?.Requests ?? []).Where(value => value.State == "queued" && !(_runtimeStatus?.Working == true && value.Identifier == _runtimeStatus.Request)).OrderBy(value => value.SubmittedAt ?? DateTimeOffset.MaxValue).ThenBy(value => value.Identifier, StringComparer.Ordinal)) QueuedRequests.Add(row);
        ValidationChecks.Clear(); foreach (var check in _runtimeStatus?.Checks ?? []) ValidationChecks.Add(check);
        ProcessorChildren.Clear(); foreach (var child in _runtimeStatus?.Children ?? []) ProcessorChildren.Add(child);
        NotifyQueueStatus();
    }

    /// <summary>Enables optional read-only observation while the queue view is open; never dispatches tasks or calls backend controls.</summary>
    private void ConfigureQueueStatusRefresh()
    {
        _queueStatusTimer ??= new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _queueStatusTimer.Tick -= QueueStatusTick;
        if (LiveQueueStatus && ShowQueue) { _queueStatusTimer.Tick += QueueStatusTick; _queueStatusTimer.Start(); }
        else _queueStatusTimer.Stop();
    }

    /// <summary>Coalesces metadata refresh with existing user operations and never prompts for credentials or activates a publisher.</summary>
    private async void QueueStatusTick(object? sender, EventArgs arguments)
    {
        if (CanOperate && SelectedRepository is not null && ShowQueue) await ExistingQueueActionAsync(ExistingQueueRemote.Length > 0 ? "remote" : "local");
    }
}
