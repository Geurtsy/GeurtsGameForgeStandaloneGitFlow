// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GeurtsGameForge.GitFlow.Desktop;

public partial class MainWindow
{
    /// <summary>Routes observations, reviewed publisher controls and archive reads without loading a scheduler.</summary>
    private async void ExistingQueueAction(object? sender, RoutedEventArgs arguments)
    {
        if (Model is not null && sender is Button button) await Model.ExistingQueueActionAsync(button.Tag?.ToString() ?? "local");
    }

    /// <summary>Routes explicit provider diagnostics independently of publisher execution.</summary>
    private async void CodexAction(object? sender, RoutedEventArgs arguments)
    {
        if (Model is not null && sender is Button button) await Model.CodexActionAsync(button.Tag?.ToString() ?? "");
    }
}
