// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.ObjectModel;

namespace GeurtsGameForge.GitFlow.Desktop;

public sealed partial class MainViewModel
{
    private PublisherControlPlan? _publisherPlan;
    private NativeQueueArchive? _nativeArchive;
    private ExistingQueueRequest? _selectedArchiveRow;
    private string _publisherPython = "", _publisherTitle = "", _publisherSummary = "", _publisherSize = "patch", _publisherDependencies = "", _publisherAccount = "";
    private string _publisherReview = "Review one existing-publisher action before approving it. No native scheduler is present.", _archiveStatus = "Former native data remains intact. Read its archive explicitly; no scheduler, migration or recovery is started.", _archiveDetails = "Select a preserved record.";
    private bool _publisherConfirmed, _publisherUsageConfirmed;
    private int _archivePage, _archiveHistoryPage;
    private ExistingQueueRequest[] _archiveRecords = [];
    public ObservableCollection<ExistingQueueRequest> ArchiveRows { get; } = [];
    public string[] PublisherSizes { get; } = ["patch", "minor", "major"];
    public string PublisherPython { get => _publisherPython.Length == 0 ? _state.PublisherPython.Length == 0 ? ExistingQueueControl.FindPython() : _state.PublisherPython : _publisherPython; set { Set(ref _publisherPython, value); InvalidatePublisher(); } }
    public string PublisherTitle { get => _publisherTitle; set { Set(ref _publisherTitle, value); InvalidatePublisher(); } }
    public string PublisherSummary { get => _publisherSummary; set { Set(ref _publisherSummary, value); InvalidatePublisher(); } }
    public string PublisherSize { get => _publisherSize; set { Set(ref _publisherSize, value); InvalidatePublisher(); } }
    public string PublisherDependencies { get => _publisherDependencies; set { Set(ref _publisherDependencies, value); InvalidatePublisher(); } }
    public string PublisherAccount { get => _publisherAccount; set { Set(ref _publisherAccount, value); PublisherUsageConfirmed = false; PublisherConfirmed = false; } }
    public bool PublisherConfirmed { get => _publisherConfirmed; set => Set(ref _publisherConfirmed, value); }
    public bool PublisherUsageConfirmed { get => _publisherUsageConfirmed; set => Set(ref _publisherUsageConfirmed, value); }
    public string PublisherReview { get => _publisherReview; private set { Set(ref _publisherReview, value); NotifyPublisherPresentation(); } }
    public bool HasPublisherReview => _publisherPlan is not null;
    public bool PublisherUsesProvider => _publisherPlan?.ProviderUsage == true;
    public string PublisherActionSummary => _publisherPlan is not { } plan ? "Choose an action to review. Nothing runs until you confirm it. Previous results are available in Full action details and result." :
        (plan.Action switch
        {
            "request-stop" => "Ask the worker to stop after its current task. That task may still finish and publish changes. This does not cancel it immediately.",
            "resume-service" => "Allow this queue to restart. This clears the stop instruction; it does not launch the worker.",
            "start-service" => "Start the existing queue worker. It may immediately process tasks and publish changes, and it continues after you close GitFlow.",
            _ => $"Add task: {plan.Title}\nSubmit saved commit {plan.Source} only. The existing worker may immediately process and publish it."
        }) + $"\nProject: {plan.Repository}\nConnection: {plan.Remote}" + (plan.ProviderUsage ? "\nAutomatic AI repair is enabled. This may send repository content to the provider and use the account you approve below. Read the full action details for the exact repair settings." : "");
    /// <summary>Updates confirmation visibility without changing the reviewed action or its authorization.</summary>
    private void NotifyPublisherPresentation() { Changed(nameof(HasPublisherReview)); Changed(nameof(PublisherUsesProvider)); Changed(nameof(PublisherActionSummary)); }
    public string ArchiveStatus { get => _archiveStatus; private set => Set(ref _archiveStatus, value); }
    public string ArchiveDetails { get => _archiveDetails; private set => Set(ref _archiveDetails, value); }
    public ExistingQueueRequest? SelectedArchiveRow
    {
        get => _selectedArchiveRow;
        set { Set(ref _selectedArchiveRow, value); _archiveHistoryPage = 0; ArchiveDetails = value?.Details ?? "Select a preserved record."; }
    }

    /// <summary>Invalidates approval whenever the selected repository or reviewed action inputs change.</summary>
    private void InvalidatePublisher() { _publisherPlan = null; PublisherConfirmed = false; PublisherUsageConfirmed = false; PublisherReview = "No current publisher action approved; prepare a fresh review."; }

    /// <summary>Handles deliberate existing-owner controls and read-only former-history pages through shared services.</summary>
    private async Task<bool> HandlePublisherActionAsync(string action, CancellationToken cancellationToken)
    {
        if (action.StartsWith("review_", StringComparison.Ordinal))
        {
            InvalidatePublisher();
            var controller = new ExistingQueueControl(_git!, Path.Combine(StateDirectory, "PublisherActions"));
            var ownerAction = action switch { "review_submit" => "submit", "review_graceful_stop" => "request-stop", "review_resume_service" => "resume-service", "review_start_service" => "start-service", _ => throw new IOException("Unsupported reviewed owner action.") };
            _publisherPlan = await controller.ReviewAsync(SelectedRepository?.Path ?? throw new IOException("Select the repository whose existing publisher you want to control."), _state.Preferences, PublisherPython, ownerAction, PublisherTitle, PublisherSummary, PublisherSize,
                PublisherDependencies.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), cancellationToken);
            PublisherReview = _publisherPlan.Review;
            var updated = _state with { PublisherPython = PublisherPython }; await _store!.SaveAsync(updated, cancellationToken); _state = updated;
            return true;
        }
        if (action == "execute")
        {
            var plan = _publisherPlan ?? throw new IOException("Review an existing-publisher action first.");
            if (SelectedRepository?.Path != plan.Repository) throw new IOException("Selected repository changed; review again.");
            var confirmed = PublisherConfirmed; var usage = PublisherUsageConfirmed;
            _publisherPlan = null; PublisherConfirmed = false; PublisherUsageConfirmed = false; NotifyPublisherPresentation();
            var result = await new ExistingQueueControl(_git!, Path.Combine(StateDirectory, "PublisherActions")).ExecuteAsync(plan, _state.Preferences, confirmed, PublisherAccount, usage, cancellationToken);
            PublisherReview = result.State + "\n" + result.Detail + "\nEvidence: " + result.EvidenceDirectory;
            // The owner publishes request refs without updating cached tracking refs. Show the acknowledged submission from its actual remote.
            if (plan.Action == "submit") ExistingQueueRemote = plan.Remote;
            await InspectExistingQueueAsync(cancellationToken, plan.Action == "submit");
            return true;
        }
        if (action.StartsWith("archive", StringComparison.Ordinal))
        {
            _nativeArchive ??= new(StateDirectory);
            if (action == "archive")
            {
                _archiveRecords = await Task.Run(_nativeArchive.Read, cancellationToken); _archivePage = 0; SelectedArchiveRow = null;
                ArchiveStatus = _nativeArchive.Status;
                if (_state.CodexDiagnostics is null && _nativeArchive.ReadCodexSettings() is { } settings) { CodexExecutable = settings.Executable; CodexModel = settings.DefaultModel; CodexReasoning = settings.DefaultReasoning; }
            }
            else if (action == "archive_next") _archivePage = Math.Min(_archivePage + 1, Math.Max(0, (_archiveRecords.Length - 1) / 100));
            else if (action == "archive_previous") _archivePage = Math.Max(0, _archivePage - 1);
            else if (action is "archive_history" or "archive_history_next" or "archive_history_previous")
            {
                if (SelectedArchiveRow is null) throw new IOException("Select a preserved native task.");
                if (action == "archive_history_next") _archiveHistoryPage++;
                if (action == "archive_history_previous") _archiveHistoryPage = Math.Max(0, _archiveHistoryPage - 1);
                ArchiveDetails = SelectedArchiveRow.Details + "\n" + await Task.Run(() => _nativeArchive.History(SelectedArchiveRow.Identifier, _archiveHistoryPage), cancellationToken);
            }
            if (action is "archive" or "archive_next" or "archive_previous")
            {
                ArchiveRows.Clear(); foreach (var value in _archiveRecords.Skip(_archivePage * 100).Take(100)) ArchiveRows.Add(value);
            }
            ArchiveStatus = _nativeArchive.Status + $"\nTask page {_archivePage + 1}; {_archiveRecords.Length} preserved records. History page {_archiveHistoryPage + 1}, up to 100 rows per table; use Next to inspect later history.";
            return true;
        }
        return false;
    }
}
