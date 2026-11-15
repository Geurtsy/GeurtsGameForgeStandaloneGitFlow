// IMPORTANT: Follow the selected Geurts technical, automation and folder ownership instructions.
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace GeurtsGameForge.GitFlow.Desktop;

public partial class MainWindow
{
    /// <summary>Closes normally only after the independent update helper accepts the explicitly requested installation.</summary>
    private async void ApplicationUpdateAction(object? sender, RoutedEventArgs arguments)
    {
        if (Model is null || sender is not Button button || button.Tag is not string action) return;
        await Model.ApplicationUpdateActionAsync(action);
        if (Model.ApplicationUpdateRestartReady) Close();
    }
}
