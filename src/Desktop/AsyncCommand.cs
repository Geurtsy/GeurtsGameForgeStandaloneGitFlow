// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Windows.Input;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Exposes guarded asynchronous view-model actions through standard desktop command bindings.</summary>
public sealed class AsyncCommand(Func<object?, Task> execute, Func<bool>? available = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;

    /// <summary>Disables a command when its owning workflow cannot safely accept another operation.</summary>
    public bool CanExecute(object? parameter) => available?.Invoke() ?? true;

    /// <summary>Dispatches an action whose view-model boundary owns cancellation and error presentation.</summary>
    public async void Execute(object? parameter)
    {
        if (CanExecute(parameter)) await execute(parameter);
    }

    /// <summary>Refreshes bound controls after workflow availability changes.</summary>
    public void Refresh() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
