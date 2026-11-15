// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Owns desktop services and their cleanup; damaged settings open in preservation mode.</summary>
public partial class App : Application
{
    private StateStore? _store;
    public static string DefaultDataDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeurtsGameForge", "GitFlow");

    /// <summary>Loads the local application resources without contacting external services.</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Creates the independent window or performs a hidden native startup check for release validation.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            var arguments = lifetime.Args ?? [];
            var dataDirectory = Argument(arguments, "--data-directory") ?? DefaultDataDirectory;
            DiagnosticLog? diagnostics = null;
            string? failure = null;
            var state = new ApplicationState();
            try
            {
                _store = new StateStore(dataDirectory);
                diagnostics = new DiagnosticLog(dataDirectory);
                state = _store.Load();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                failure = DiagnosticLog.Redact(exception.Message);
            }
            var model = new MainViewModel(_store, diagnostics, state, failure);
            var window = new MainWindow { DataContext = model, Width = state.Preferences.WindowWidth, Height = state.Preferences.WindowHeight };
            model.ApplyAppearance();
            var startupReport = Argument(arguments, "--startup-check");
            if (startupReport is not null)
            {
                // Construct the real native window and XAML, but never show it or take desktop focus.
                lifetime.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                Dispatcher.UIThread.Post(async () =>
                {
                    var code = 0;
                    try
                    {
                        var startupClock = Stopwatch.StartNew();
                        await model.InitializeAsync();
                        var projectSelection = Argument(arguments, "--select-project");
                        if (projectSelection is not null) await model.RegisterRepositoryAsync(projectSelection);
                        var initializationMilliseconds = startupClock.ElapsedMilliseconds;
                        using var currentProcess = Process.GetCurrentProcess();
                        var cpuBefore = currentProcess.TotalProcessorTime;
                        await Task.Delay(500);
                        currentProcess.Refresh();
                        await File.WriteAllTextAsync(startupReport, JsonSerializer.Serialize(new
                        {
                            version = "0.8.1", nativeWindowCreated = window.PlatformImpl is not null,
                            milestoneTwoControlsLoaded = window.FindControl<ListBox>("ChangedFiles") is not null && window.FindControl<ListBox>("LargeFileRows") is not null,
                            applicationUpdateControlsLoaded = window.FindControl<Expander>("ApplicationUpdatesPanel") is not null,
                            existingPublisherControlsLoaded = window.FindControl<Expander>("PublisherControlPanel") is not null,
                            nativeSchedulerRemoved = typeof(GitClient).Assembly.GetType("GeurtsGameForge.GitFlow.QueueRunner") is null,
                            nativeDatabaseCreated = File.Exists(Path.Combine(model.StateDirectory, "Queue", "queue.sqlite3")),
                            milestoneFourControlsLoaded = window.FindControl<TextBox>("CodexExecutableSetting") is not null,
                            formerNativeArchiveAvailable = window.FindControl<Expander>("NativeArchivePanel") is not null,
                            codexStatus = model.CodexStatus,
                            queueStatus = model.ExistingQueueStatus,
                            unityAssemblyLoaded = AppDomain.CurrentDomain.GetAssemblies().Any(assembly => assembly.GetName().Name?.StartsWith("Unity", StringComparison.Ordinal) == true),
                            git = model.GitVersion, startupError = model.ErrorMessage,
                            repositoryCount = model.Repositories.Count, initializationMilliseconds,
                            hiddenIdleSampleMilliseconds = 500, hiddenIdleCpuMilliseconds = (currentProcess.TotalProcessorTime - cpuBefore).TotalMilliseconds,
                            workingSetBytes = currentProcess.WorkingSet64,
                            unityProcessesRunning = Process.GetProcessesByName("Unity").Length,
                            unityHubProcessesRunning = Process.GetProcessesByName("Unity Hub").Length
                        }));
                        if (!string.IsNullOrEmpty(model.ErrorMessage)) code = 1;
                    }
                    catch (Exception exception)
                    {
                        await File.WriteAllTextAsync(startupReport, DiagnosticLog.Redact(exception.ToString()));
                        code = 1;
                    }
                    finally { window.DataContext = null; window.Close(); lifetime.Shutdown(code); }
                });
            }
            else
            {
                lifetime.MainWindow = window;
                window.Opened += async (_, _) =>
                {
                    await model.InitializeAsync();
                    var receipt = Argument(arguments, "--application-update-receipt");
                    if (receipt is not null && !model.HasError) model.ConfirmApplicationUpdate(receipt);
                    var projectSelection = Argument(arguments, "--select-project");
                    if (projectSelection is not null) await model.RegisterRepositoryAsync(projectSelection);
                };
            }
            lifetime.Exit += (_, _) => { model.Dispose(); _store?.Dispose(); };
        }
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Reads a supported paired command-line option without interpreting arbitrary commands.</summary>
    private static string? Argument(string[] arguments, string name)
    {
        var position = Array.IndexOf(arguments, name);
        return position >= 0 && position + 1 < arguments.Length ? arguments[position + 1] : null;
    }
}
