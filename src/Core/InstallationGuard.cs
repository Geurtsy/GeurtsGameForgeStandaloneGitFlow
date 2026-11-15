// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Shares binary-replacement quiescence with every desktop instance, independent of its selected data/profile directory.</summary>
public static class InstallationGuard
{
    public static string CoordinationDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GeurtsGameForge", "GitFlowOperations");
    public static string GatePath => Path.Combine(CoordinationDirectory, "installation.lock");

    /// <summary>Holds a shared read lease for the whole desktop lifetime; the installer needs an exclusive lease before replacing/removing files.</summary>
    public static IDisposable HoldDesktop()
    {
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "installation.pending"))) throw new IOException("GitFlow installation/removal was interrupted. Preserve data and run the same or a newer compatible installer to repair binaries; no queue or Git rollback is implied.");
        Directory.CreateDirectory(CoordinationDirectory);
        RepositoryOperations.RejectLinks(CoordinationDirectory);
        try { return new FileStream(GatePath, FileMode.OpenOrCreate, FileAccess.Read, FileShare.Read); }
        catch (IOException exception) { throw new IOException("GitFlow installation/update/removal is active. Finish or cancel setup, then launch again.", exception); }
    }

    /// <summary>Checks retained process/recovery ownership without migrating or opening a live queue database and without changing state.</summary>
    public static string ProbeQuiescence(string? testCoordinationDirectory = null)
    {
        var root = testCoordinationDirectory ?? CoordinationDirectory;
        try
        {
            RepositoryOperations.RejectLinks(root);
            var journal = new OperationJournal(root);
            if (journal.Pending() is not null || File.Exists(Path.Combine(root, "manual_process.json"))) return "Recovery evidence is retained. Launch the existing version and reconcile before upgrade/removal; no process will be killed.";
            foreach (var file in new[] { "runner.lock", "mutation.lock" })
            {
                var path = Path.Combine(root, file); if (!File.Exists(path)) continue;
                using var lease = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            }
            return "";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { return "Application busy or recovery state unreadable: " + DiagnosticLog.Redact(exception.Message); }
    }
}
