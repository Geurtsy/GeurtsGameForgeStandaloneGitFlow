// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Adapts native file pickers and clipboard services to the shared desktop workflow model.</summary>
public partial class MainWindow : Window
{
    private bool _closingAfterSave;
    private bool _closeInProgress;
    private double _lastConsoleHeight = 210;
    private MainViewModel? Model => DataContext as MainViewModel;

    /// <summary>Loads native controls and restores console geometry once the desktop model is assigned.</summary>
    public MainWindow()
    {
        InitializeComponent();
        DiagnosticsPanel.PropertyChanged += (_, arguments) =>
        {
            if (arguments.Property == Expander.IsExpandedProperty) UpdateDiagnosticsLayout();
        };
        DataContextChanged += (_, _) =>
        {
            if (Model is null) return;
            _lastConsoleHeight = Model.ConsoleHeight;
            if (DiagnosticsPanel.IsExpanded) WorkspaceGrid.RowDefinitions[4].Height = new GridLength(_lastConsoleHeight);
        };
        Closing += OnClosing;
    }

    /// <summary>Gives the workspace its full height until the user opens technical events.</summary>
    private void UpdateDiagnosticsLayout()
    {
        if (Model is null) return;
        var row = WorkspaceGrid.RowDefinitions[4];
        if (!DiagnosticsPanel.IsExpanded && row.Height.IsAbsolute) _lastConsoleHeight = Math.Clamp(row.Height.Value, 100, 600);
        row.Height = DiagnosticsPanel.IsExpanded ? new GridLength(_lastConsoleHeight) : GridLength.Auto;
    }

    /// <summary>Lets the user select an existing working directory; no repository is initialized or cloned.</summary>
    private async void AddRepository(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null) return;
        try
        {
            var selection = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "Register an existing Git checkout", AllowMultiple = false
            });
            var path = selection.FirstOrDefault()?.TryGetLocalPath();
            if (path is not null) await Model.RegisterRepositoryAsync(path);
        }
        catch (Exception exception) { Model.ReportFailure(exception); }
    }

    /// <summary>Selects an executable path without executing or saving it until the explicit validation action.</summary>
    private async void BrowseGit(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null) return;
        try
        {
            var selection = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select Git executable", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("Executable") { Patterns = ["*.exe"] }]
            });
            var path = selection.FirstOrDefault()?.TryGetLocalPath();
            if (path is not null) Model.GitExecutable = path;
        }
        catch (Exception exception) { Model.ReportFailure(exception); }
    }

    /// <summary>Copies the filtered bounded console view through the platform clipboard.</summary>
    private async void CopyDiagnostics(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null) return;
        try
        {
            if (Clipboard is null) throw new InvalidOperationException("The platform clipboard is unavailable.");
            await Clipboard.SetTextAsync(Model.ConsoleText);
        }
        catch (Exception exception) { Model.ReportFailure(exception); }
    }

    /// <summary>Exports filtered redacted history only to the destination explicitly chosen by the user.</summary>
    private async void ExportDiagnostics(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Export filtered diagnostics", SuggestedFileName = $"gitflow-{DateTime.Now:yyyyMMdd-HHmmss}.log",
                FileTypeChoices = [new FilePickerFileType("Log file") { Patterns = ["*.log"] }], ShowOverwritePrompt = true
            });
            if (file is null) return;
            await using var output = await file.OpenWriteAsync();
            output.SetLength(0);
            await using var writer = new StreamWriter(output);
            foreach (var value in Model.FilteredEvents()) await writer.WriteLineAsync(value.Display);
        }
        catch (Exception exception) { Model.ReportFailure(exception); }
    }

    /// <summary>Waits for cancellation and layout persistence before closing without discarding in-flight writes.</summary>
    private async void OnClosing(object? sender, WindowClosingEventArgs arguments)
    {
        if (_closingAfterSave || Model is null) return;
        arguments.Cancel = true;
        if (_closeInProgress) return;
        _closeInProgress = true;
        // Closing the app never stops or cancels the independent repository publisher.
        IsEnabled = false;
        if (Model.IsBusy)
        {
            Model.CancelCommand.Execute(null);
            // The owned reads have finite deadlines; allow their cleanup before releasing the settings lock.
            while (Model.IsBusy) await Task.Delay(50);
        }
        await Model.SaveLayoutAsync(DiagnosticsPanel.IsExpanded ? WorkspaceGrid.RowDefinitions[4].ActualHeight : _lastConsoleHeight, Width, Height);
        _closingAfterSave = true;
        Close();
    }
}
