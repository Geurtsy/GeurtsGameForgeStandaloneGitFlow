// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace GeurtsGameForge.GitFlow.Desktop;

public partial class MainWindow
{
    /// <summary>Reads only current UI selections; selecting rows does not stage or unstage them.</summary>
    private string[] SelectedPaths() => ChangedFiles.SelectedItems?.OfType<ChangedFile>().Select(value => value.Path).ToArray() ?? [];
    /// <summary>Prepares an exact whole-file staging review.</summary>
    private async void ReviewStage(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("stage", SelectedPaths()); }
    /// <summary>Prepares an index-only unstage review.</summary>
    private async void ReviewUnstage(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("unstage", SelectedPaths()); }
    /// <summary>Reviews the entire index and effective commit identity.</summary>
    private async void ReviewCommit(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("commit", []); }
    /// <summary>Reviews creation of a local branch without switching the selected checkout.</summary>
    private async void ReviewBranch(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("branch", []); }
    /// <summary>Reviews a clean local branch switch with implicit LFS downloads disabled.</summary>
    private async void ReviewSwitch(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("switch", []); }
    /// <summary>Reviews linked-worktree creation using the resolved local base.</summary>
    private async void ReviewWorktree(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewGitActionAsync("worktree", []); }
    /// <summary>Adopts an already registered workspace association without changing its files.</summary>
    private async void AdoptWorktree(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.AdoptWorkspaceAsync(); }
    /// <summary>Dispatches only the current explicitly reviewed and trusted plan.</summary>
    private async void ApproveGitAction(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ApproveGitActionAsync(); }
    /// <summary>Reads configuration and hook metadata without running their scripts.</summary>
    private async void ReviewConfiguration(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReviewConfigurationAsync(); }
    /// <summary>Accepts the exact currently displayed trust review for this session.</summary>
    private void AcceptTrust(object? sender, RoutedEventArgs arguments) => Model?.AcceptConfigurationTrust();
    /// <summary>Loads the selected working-file comparison through the bounded preview service.</summary>
    private async void PreviewWorking(object? sender, RoutedEventArgs arguments) { if (Model is not null && ChangedFiles.SelectedItem is ChangedFile file) await Model.PreviewFileAsync(file, false); }
    /// <summary>Loads the selected staged comparison through the bounded preview service.</summary>
    private async void PreviewStaged(object? sender, RoutedEventArgs arguments) { if (Model is not null && ChangedFiles.SelectedItem is ChangedFile file) await Model.PreviewFileAsync(file, true); }
    /// <summary>Updates selection count only; selection itself never authorizes a write.</summary>
    private void FileSelectionChanged(object? sender, SelectionChangedEventArgs arguments) => Model?.SetSelectionCount(SelectedPaths().Length);
    /// <summary>Moves to the previous bounded changed-file page.</summary>
    private void PreviousChangePage(object? sender, RoutedEventArgs arguments) => Model?.ChangePage(-1);
    /// <summary>Moves to the next bounded changed-file page.</summary>
    private void NextChangePage(object? sender, RoutedEventArgs arguments) => Model?.ChangePage(1);
    /// <summary>Inspects current LFS paths without scanning the cache or starting a transfer.</summary>
    private async void InspectLargeFiles(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.InspectLargeFilesAsync(); }
    /// <summary>Plans exact selected LFS paths and verifies their selected local objects.</summary>
    private async void PlanLargeFiles(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.PlanLargeFilesAsync(LargeFileRows.SelectedItems?.OfType<LargeFileEntry>().Select(value => value.Path).ToArray() ?? []); }
    /// <summary>Approves cached materialisation with no network action.</summary>
    private async void UseCachedLargeFiles(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.MaterialiseAsync(false); }
    /// <summary>Approves only the displayed missing-object endpoint/scope and subsequent materialisation.</summary>
    private async void DownloadLargeFiles(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.MaterialiseAsync(true); }
    /// <summary>Reconciles retained operations through real Git observations without replay.</summary>
    private async void ReconcileOperations(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.ReconcileOperationsAsync(); }
    /// <summary>Acknowledges the exact entered review-required operation after human inspection.</summary>
    private async void AcknowledgeOperation(object? sender, RoutedEventArgs arguments) { if (Model is not null) await Model.AcknowledgeOperationAsync(); }

    /// <summary>Selects a parent for a new destination; no folder is created by the picker.</summary>
    private async void BrowseWorkspaceParent(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null) return;
        try
        {
            var selection = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Choose parent for a new worktree", AllowMultiple = false });
            var path = selection.FirstOrDefault()?.TryGetLocalPath();
            if (path is not null) Model.WorkspacePath = Path.Combine(path, "GitFlowWorkspace");
        }
        catch (Exception exception) { Model.ReportFailure(exception); }
    }
}
