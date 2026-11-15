// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.ObjectModel;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Connects explicit Git review/trust controls to shared services without shell commands in views.</summary>
public sealed partial class MainViewModel
{
    private RepositoryOperations? _operations;
    private OperationJournal? _journal;
    private LargeFileService? _largeFiles;
    private TrustReview? _trustReview;
    private string? _acceptedTrust;
    private GitOperationPlan? _reviewPlan;
    private LargeFilePlan? _largePlan;
    private string _reviewText = "Select an action to prepare a review. Nothing is executed by selecting a row.";
    private string _trustText = "Repository scripts, filters, signing and transfer helpers are not trusted yet.";
    private string _previewText = "Select a file, then choose working or staged preview. Plain text only; no markup is executed.";
    private string _previewLabel = "No preview";
    private string _commitMessage = "";
    private string _branchName = "";
    private string _baseRevision = "HEAD";
    private string _workspacePath = "";
    private string _workspaceLabel = "";
    private string _largeRemote = "";
    private string _largeSummary = "Inspect current-revision LFS files, then plan selected content. No download occurs on inspection.";
    private string _operationHistory = "No operation records observed.";
    private string _acknowledgeIdentifier = "";
    private string _changeFilter = "All";
    private int _changePage;
    private int _selectionCount;
    public ObservableCollection<LargeFileEntry> LargeFiles { get; } = [];
    public string[] ChangeFilters { get; } = ["All", "Staged", "Unstaged", "Untracked", "Conflicted"];
    public string ReviewText { get => _reviewText; private set => Set(ref _reviewText, value); }
    public string TrustText { get => _trustText; private set => Set(ref _trustText, value); }
    public string PreviewText { get => _previewText; private set => Set(ref _previewText, value); }
    public string PreviewLabel { get => _previewLabel; private set => Set(ref _previewLabel, value); }
    public string CommitMessage { get => _commitMessage; set { Set(ref _commitMessage, value); ClearReview(); } }
    public string BranchName { get => _branchName; set { Set(ref _branchName, value); ClearReview(); InvalidatePublisher(); } }
    public string BaseRevision { get => _baseRevision; set { Set(ref _baseRevision, value); ClearReview(); InvalidatePublisher(); } }
    public string WorkspacePath { get => _workspacePath; set { Set(ref _workspacePath, value); ClearReview(); InvalidatePublisher(); } }
    public string WorkspaceLabel { get => _workspaceLabel; set { Set(ref _workspaceLabel, value); ClearReview(); } }
    public string LargeRemote { get => _largeRemote; set { Set(ref _largeRemote, value); _largePlan = null; NotifyGitTools(); } }
    public string LargeSummary { get => _largeSummary; private set => Set(ref _largeSummary, value); }
    public string OperationHistory { get => _operationHistory; private set => Set(ref _operationHistory, value); }
    public string AcknowledgeIdentifier { get => _acknowledgeIdentifier; set => Set(ref _acknowledgeIdentifier, value); }
    public string ChangeFilter { get => _changeFilter; set { Set(ref _changeFilter, value); _changePage = 0; PopulateChanges(); } }
    public string PageSummary => $"Page {_changePage + 1} · up to 100 paths per page · {_selectionCount} selected · {FilteredChanges().Count()} matching paths";
    public bool CanApproveGit => CanOperate && _reviewPlan is not null && _acceptedTrust == _reviewPlan.TrustFingerprint;
    public bool CanTrustConfiguration => CanOperate && _trustReview is not null;
    public bool CanMaterialise => CanOperate && _largePlan is not null && _acceptedTrust == _largePlan.Operation.TrustFingerprint;

    /// <summary>Creates adapters only; initialization does not acquire repository ownership or start an operation.</summary>
    private void InitializeGitTools(OperationJournal? operationJournal)
    {
        if (_git is null || _diagnostics is null) return;
        _journal = operationJournal ?? new OperationJournal();
        _operations = new RepositoryOperations(_git, _diagnostics, _journal);
        _largeFiles = new LargeFileService(_git, _operations, _diagnostics, _journal);
    }

    /// <summary>Shows a scope-bound configuration review without accepting trust or executing configured code.</summary>
    public Task ReviewConfigurationAsync() => RunOperationAsync("Review configuration", async cancellationToken =>
    {
        var identity = await SelectedIdentityAsync(cancellationToken);
        _trustReview = await _operations!.TrustAsync(identity, _state.Preferences, cancellationToken);
        TrustText = _trustReview.Summary + "\nFingerprint: " + _trustReview.Fingerprint;
    });

    /// <summary>Accepts only the currently displayed trust fingerprint for this process/session.</summary>
    public void AcceptConfigurationTrust()
    {
        if (_trustReview is null || !CanOperate) return;
        _acceptedTrust = _trustReview.Fingerprint;
        TrustText += "\nExplicitly trusted for this session. Changes invalidate this decision.";
        NotifyGitTools();
    }

    /// <summary>Prepares a review for an explicit Git action without mutating the selected repository.</summary>
    public Task ReviewGitActionAsync(string kind, string[] paths) => RunOperationAsync("Review " + kind, async cancellationToken =>
    {
        _reviewPlan = null;
        var identity = await SelectedIdentityAsync(cancellationToken);
        var argument = kind == "commit" ? CommitMessage : BranchName;
        _reviewPlan = await _operations!.PlanAsync(identity, _state.Preferences, kind, paths, argument, BaseRevision, WorkspacePath, WorkspaceLabel, cancellationToken);
        ReviewText = _reviewPlan.Summary + "\nOperation: " + _reviewPlan.Identifier;
    });

    /// <summary>Executes the exact reviewed operation and refreshes the captured repository's actual outcome.</summary>
    public Task ApproveGitActionAsync() => RunOperationAsync("Execute reviewed action", async cancellationToken =>
    {
        var plan = _reviewPlan ?? throw new InvalidOperationException("Prepare a new action review first.");
        _reviewPlan = null;
        var result = await _operations!.ExecuteAsync(plan, _state.Preferences, _acceptedTrust ?? "", cancellationToken);
        ReviewText = result.State + " · " + plan.Identifier + "\n" + result.Detail + "\nResult commit: " + result.ResultCommit;
        if (result.State == "SUCCEEDED" && plan.Kind == "commit") _commitMessage = "";
        Changed(nameof(CommitMessage));
        await InspectSelectedAsync(CancellationToken.None);
        if (result.State != "SUCCEEDED") throw new InvalidOperationException(ReviewText);
    });

    /// <summary>Loads a bounded preview and refuses to attach it to a different repository selection.</summary>
    public Task PreviewFileAsync(ChangedFile file, bool staged) => RunOperationAsync("Preview selected file", async cancellationToken =>
    {
        var registration = SelectedRepository;
        var identity = await SelectedIdentityAsync(cancellationToken);
        var result = await _operations!.PreviewAsync(identity, _state.Preferences, file, staged, cancellationToken);
        if (SelectedRepository != registration) return;
        PreviewText = result.Text; PreviewLabel = result.Path + " · " + result.Comparison;
    });

    /// <summary>Lists current LFS paths without a transfer, materialisation or cache-wide verification scan.</summary>
    public Task InspectLargeFilesAsync() => RunOperationAsync("Inspect LFS", async cancellationToken =>
    {
        var identity = await SelectedIdentityAsync(cancellationToken);
        var entries = await _largeFiles!.InspectAsync(identity, _state.Preferences, cancellationToken);
        LargeFiles.Clear(); foreach (var value in entries.Take(1000)) LargeFiles.Add(value);
        LargeSummary = $"{entries.Count} current-revision LFS paths; showing up to 1000. Inspecting downloads nothing. Select a smaller scope if this view is truncated.";
    });

    /// <summary>Reviews exact selected LFS object identities, cache verification, endpoint and materialisation eligibility.</summary>
    public Task PlanLargeFilesAsync(string[] paths) => RunOperationAsync("Plan LFS materialisation", async cancellationToken =>
    {
        _largePlan = null;
        _largePlan = await _largeFiles!.PlanAsync(await SelectedIdentityAsync(cancellationToken), _state.Preferences, paths, LargeRemote, cancellationToken);
        LargeSummary = _largePlan.Summary;
    });

    /// <summary>Separates cached-only approval from explicit approval of the displayed missing-object download scope.</summary>
    public Task MaterialiseAsync(bool approveDownload) => RunOperationAsync(approveDownload ? "Download approved missing LFS content" : "Use cached LFS content", async cancellationToken =>
    {
        var plan = _largePlan ?? throw new InvalidOperationException("Prepare a new LFS plan first.");
        _largePlan = null;
        var result = await _largeFiles!.ExecuteAsync(plan, _state.Preferences, _acceptedTrust ?? "", approveDownload, cancellationToken);
        LargeSummary = result.State + " · " + plan.Operation.Identifier + "\n" + result.Detail;
        await InspectSelectedAsync(CancellationToken.None);
        if (result.State != "SUCCEEDED") throw new InvalidOperationException(LargeSummary);
    });

    /// <summary>Registers a verified existing workspace association without changing its unfinished files or Git refs.</summary>
    public Task AdoptWorkspaceAsync() => RunOperationAsync("Inspect and adopt existing worktree", async cancellationToken =>
    {
        var result = await _operations!.AdoptAsync(await SelectedIdentityAsync(cancellationToken), _state.Preferences, WorkspacePath, WorkspaceLabel, cancellationToken);
        ReviewText = "Recorded existing workspace: " + result.Path + "\nBranch: " + result.Branch + "\nExisting unfinished files retained.";
    });

    /// <summary>Reconciles retained intents against actual state without replaying any action.</summary>
    public Task ReconcileOperationsAsync() => RunOperationAsync("Reconcile operation history", async cancellationToken =>
    {
        await _operations!.ReconcileAsync(await SelectedIdentityAsync(cancellationToken), _state.Preferences, cancellationToken);
        UpdateOperationHistory();
    });

    /// <summary>Acknowledges only the exact typed operation identity after the human inspected retained state.</summary>
    public Task AcknowledgeOperationAsync() => RunOperationAsync("Acknowledge inspected operation", async cancellationToken =>
    {
        await _operations!.AcknowledgeAsync(await SelectedIdentityAsync(cancellationToken), AcknowledgeIdentifier.Trim());
        UpdateOperationHistory();
    });

    /// <summary>Changes only display pagination; selection does not stage any files.</summary>
    public void ChangePage(int direction)
    {
        if (!CanOperate) return;
        _changePage = Math.Clamp(_changePage + direction, 0, Math.Max(0, (FilteredChanges().Count() - 1) / 100));
        PopulateChanges();
    }

    /// <summary>Reports current UI selection independently of index state.</summary>
    public void SetSelectionCount(int count) { _selectionCount = count; Changed(nameof(PageSummary)); }

    /// <summary>Resolves the selected immutable identity through Git before invoking a service.</summary>
    private Task<RepositoryIdentity> SelectedIdentityAsync(CancellationToken cancellationToken) =>
        _operations!.IdentityAsync(SelectedRepository?.Path ?? throw new InvalidOperationException("Select a repository first."), _state.Preferences, cancellationToken);

    /// <summary>Filters actual observed rows while retaining files that belong in both staged and working views.</summary>
    private IEnumerable<ChangedFile> FilteredChanges() => (_snapshot?.Changes ?? []).Where(file => ChangeFilter switch
    {
        "Staged" => file.IsStaged, "Unstaged" => !file.IsUntracked && file.WorkingStatus != ' ',
        "Untracked" => file.IsUntracked, "Conflicted" => file.IsConflict, _ => true
    });

    /// <summary>Pages the display list so large repositories do not create one control per changed path.</summary>
    private void PopulateChanges()
    {
        Changes.Clear(); foreach (var value in FilteredChanges().Skip(_changePage * 100).Take(100)) Changes.Add(value);
        _selectionCount = 0; Changed(nameof(PageSummary));
    }

    /// <summary>Reads bounded operation summaries without starting reconciliation or acquiring a write lock.</summary>
    private void UpdateOperationHistory()
    {
        if (_snapshot is null || _journal is null) return;
        var identity = new RepositoryIdentity(_snapshot.Root, _snapshot.CommonDirectory, "");
        var records = _journal.Read(identity);
        OperationHistory = records.Count == 0 ? "No retained operations." : string.Join('\n', records.OrderBy(value => value.UpdatedAt).TakeLast(20)
            .Select(value => $"{value.Plan.Identifier} · {value.Plan.Kind} · {value.State}\n{value.Detail}"));
    }

    /// <summary>Invalidates repository-bound previews and trust when the selection changes.</summary>
    private void InvalidateGitTools()
    {
        _reviewPlan = null; _largePlan = null; _trustReview = null; _acceptedTrust = null; _changePage = 0;
        PreviewText = "No preview for this selection."; PreviewLabel = "No preview";
        TrustText = "Review this repository's configuration before any write.";
        ReviewText = "No action reviewed for this selection."; LargeFiles.Clear();
        OperationHistory = "Operation history has not been observed for this selection.";
        NotifyGitTools();
    }

    /// <summary>Invalidates a prepared review when its form values change.</summary>
    private void ClearReview() { _reviewPlan = null; Changed(nameof(CanApproveGit)); }

    /// <summary>Refreshes button availability after trust, busy-state or review changes.</summary>
    private void NotifyGitTools()
    {
        Changed(nameof(CanApproveGit)); Changed(nameof(CanTrustConfiguration)); Changed(nameof(CanMaterialise));
    }
}
