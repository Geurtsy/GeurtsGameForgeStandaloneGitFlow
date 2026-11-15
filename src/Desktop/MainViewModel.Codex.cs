// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Collections.ObjectModel;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Retains optional standalone provider diagnostics; the existing publisher owns all task execution and its own account/configuration.</summary>
public sealed partial class MainViewModel
{
    private CodexAdapter? _codex;
    private string _codexExecutable = "", _codexModel = "", _codexReasoning = "", _codexStatus = "Not checked. Standalone diagnostics do not configure or execute the repository publisher.", _loginText = "";
    private bool _authConfirmed;
    private string? _advertisedModel;
    public ObservableCollection<string> CodexModels { get; } = [];
    public string CodexExecutable { get => _codexExecutable; set => Set(ref _codexExecutable, value); }
    public string CodexModel { get => _codexModel; set => Set(ref _codexModel, value); }
    public string CodexReasoning { get => _codexReasoning; set => Set(ref _codexReasoning, value); }
    public string? CodexAdvertisedModel { get => _advertisedModel; set { Set(ref _advertisedModel, value); if (value is not null) CodexModel = value; } }
    public string CodexStatus { get => _codexStatus; private set => Set(ref _codexStatus, value); }
    public string CodexLoginText { get => _loginText; private set => Set(ref _loginText, value); }
    public bool CodexAuthConfirmed { get => _authConfirmed; set => Set(ref _authConfirmed, value); }

    /// <summary>Loads desktop-owned diagnostic choices only; no database, runner, provider process or profile setup is started.</summary>
    private void InitializeCodex()
    {
        if (_store is null || _startupFailure is not null) return;
        _codex = new(Path.Combine(StateDirectory, "CodexProfile"));
        var settings = _state.CodexDiagnostics ?? new CodexSettings();
        CodexExecutable = settings.Executable; CodexModel = settings.DefaultModel; CodexReasoning = settings.DefaultReasoning;
    }

    /// <summary>Handles deliberate diagnostics/account actions without starting tasks or changing the existing publisher's settings.</summary>
    public Task CodexActionAsync(string action) => RunOperationAsync("Codex diagnostics " + action, async cancellationToken =>
    {
        var adapter = _codex ?? throw new IOException("Standalone diagnostics unavailable.");
        var settings = new CodexSettings(CodexExecutable.Trim(), CodexModel.Trim(), CodexReasoning.Trim());
        if (action == "save")
        {
            var updated = _state with { CodexDiagnostics = settings }; await _store!.SaveAsync(updated, cancellationToken); _state = updated;
            CodexStatus = "Saved standalone diagnostics choices. Repository publisher configuration/account unchanged.";
        }
        else if (action == "check")
        {
            var connection = await adapter.CheckAsync(settings, cancellationToken);
            CodexModels.Clear(); foreach (var model in connection.Models) CodexModels.Add(model.Identifier);
            CodexStatus = $"{connection.State} · {connection.AuthenticationMode}\nAccount reference {connection.AccountReference}\n{connection.WorkspaceReference}\n{connection.ToolVersion} · sandbox {connection.SandboxStatus}\n{connection.Detail}\nStandalone diagnostics only; publisher account/model/policy remain independent.";
        }
        else if (action == "setup") CodexStatus = await adapter.SetupSandboxAsync(settings, false, cancellationToken);
        else if (action == "logout") { await adapter.LogoutAsync(settings, CodexAuthConfirmed, cancellationToken); CodexAuthConfirmed = false; CodexStatus = "Standalone diagnostic profile signed out. Publisher account unchanged."; }
        else if (action == "login")
        {
            await using var login = await adapter.BeginLoginAsync(settings, CodexAuthConfirmed, cancellationToken);
            try
            {
                CodexLoginText = "Standalone provider device sign-in: " + login.VerificationUrl + "\nOne-time code: " + login.UserCode;
                CodexStatus = await login.WaitAsync(cancellationToken) ? "Diagnostic profile signed in; no model task or publisher control approved." : "No diagnostic sign-in confirmed.";
            }
            finally { CodexLoginText = ""; CodexAuthConfirmed = false; }
        }
        else throw new IOException("Native task dispatch/review actions have been retired; use the existing Work Queue owner.");
    });
}
