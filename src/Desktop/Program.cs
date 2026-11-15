// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Avalonia;

namespace GeurtsGameForge.GitFlow.Desktop;

/// <summary>Starts the native desktop independently of Unity, a browser, or any running queue service.</summary>
internal static class Program
{
    /// <summary>Runs Avalonia using its native desktop lifetime and the current user's local settings.</summary>
    [STAThread]
    public static int Main(string[] arguments)
    {
        if (arguments.Length == 2 && arguments[0] == "--apply-application-update")
        {
            try
            {
                var code = ApplicationUpdateHandoff.ApplyAsync(arguments[1], new WindowsApplicationUpdateHost(), CancellationToken.None).GetAwaiter().GetResult();
                if (code != 0) NativeFailure("GitFlow update did not finish. Inspect the update folder beside " + arguments[1] + ". Settings, queues and history are preserved; the installer log records any partial replacement.");
                return code;
            }
            catch (Exception exception) { NativeFailure(DiagnosticLog.Redact(exception.Message)); return 16; }
        }
        if (arguments.Length == 1 && arguments[0] == "--installation-check")
        {
            var reason = InstallationGuard.ProbeQuiescence(); if (reason.Length > 0) Console.Error.WriteLine(reason); return reason.Length == 0 ? 0 : 16;
        }
        try { using var lease = InstallationGuard.HoldDesktop(); return BuildAvaloniaApp().StartWithClassicDesktopLifetime(arguments); }
        catch (IOException exception) { NativeFailure(DiagnosticLog.Redact(exception.Message)); return 16; }
    }

    /// <summary>Shows a launch failure independently when no Avalonia window can be created; no silent retry or installer override exists.</summary>
    private static void NativeFailure(string message)
    {
        Console.Error.WriteLine(message);
        if (OperatingSystem.IsWindows()) MessageBox(IntPtr.Zero, message, "GitFlow unavailable", 0x10);
    }

    /// <summary>Uses the standard Windows failure dialog only for a failed explicit launch, never for a background progress claim.</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, EntryPoint = "MessageBoxW")]
    private static extern int MessageBox(IntPtr owner, string text, string title, uint type);

    /// <summary>Configures native rendering without introducing a Unity or WebView dependency.</summary>
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect();
}
