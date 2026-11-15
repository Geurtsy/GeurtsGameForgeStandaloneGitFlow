// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Stores the independently versioned desktop preferences and repository registrations.</summary>
public sealed record ApplicationState
{
    public int SchemaVersion { get; init; } = 1;
    public List<RepositoryRegistration> Repositories { get; init; } = [];
    public string? SelectedRepositoryIdentifier { get; init; }
    public ApplicationPreferences Preferences { get; init; } = new();
    public CodexSettings? CodexDiagnostics { get; init; }
    public string PublisherPython { get; init; } = "";
    public string ApplicationUpdateReceipt { get; init; } = "";
}

/// <summary>Identifies one existing Git checkout without changing its configuration.</summary>
public sealed record RepositoryRegistration(string Identifier, string Name, string Path);

/// <summary>Contains local configuration only; authentication remains owned by Git and Codex.</summary>
public sealed record ApplicationPreferences
{
    public string GitExecutable { get; init; } = "git";
    public int OperationTimeoutSeconds { get; init; } = 30;
    public string Appearance { get; init; } = "Dark";
    public double ConsoleHeight { get; init; } = 210;
    public double WindowWidth { get; init; } = 1320;
    public double WindowHeight { get; init; } = 860;

    /// <summary>Rejects unsupported preferences before they can replace persisted settings.</summary>
    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(GitExecutable) || GitExecutable.Contains('\n') || GitExecutable.Contains('\r'))
            throw new InvalidDataException("Choose a Git executable, without command-line arguments.");
        if (GitExecutable != "git" && (!System.IO.Path.IsPathFullyQualified(GitExecutable) || !File.Exists(GitExecutable)))
            throw new InvalidDataException("Select an existing absolute Git executable path, or use git from PATH.");
        if (OperationTimeoutSeconds is < 5 or > 300)
            throw new InvalidDataException("The operation timeout must be between 5 and 300 seconds.");
        if (Appearance is not ("Dark" or "Light" or "System"))
            throw new InvalidDataException("Select Dark, Light, or System appearance.");
        if (!double.IsFinite(ConsoleHeight) || ConsoleHeight is < 100 or > 600 ||
            !double.IsFinite(WindowWidth) || WindowWidth is < 900 or > 7680 ||
            !double.IsFinite(WindowHeight) || WindowHeight is < 600 or > 4320)
            throw new InvalidDataException("Saved window dimensions are outside the supported range.");
    }
}

/// <summary>Reports local Git facts from one completed observation; remote freshness is never implied.</summary>
public sealed record RepositorySnapshot(
    string Root, string CommonDirectory, string Branch, string? Commit, string DefaultBranch,
    int? Ahead, int? Behind, IReadOnlyList<ChangedFile> Changes, IReadOnlyList<string> Branches,
    IReadOnlyList<WorktreeObservation> Worktrees, string QueueObservation, DateTimeOffset ObservedAt, string InspectionWarning = "");

/// <summary>Preserves an exact Git path and its independent index and working-directory status.</summary>
public sealed record ChangedFile(string Path, char IndexStatus, char WorkingStatus, string? OriginalPath)
{
    public bool IsUntracked => IndexStatus == '?';
    public bool IsConflict => IndexStatus == 'U' || WorkingStatus == 'U' ||
        (IndexStatus == 'A' && WorkingStatus == 'A') || (IndexStatus == 'D' && WorkingStatus == 'D');
    public bool IsStaged => !IsUntracked && IndexStatus != ' ';
    public string Status => IsUntracked ? "Untracked" : IsConflict ? "Conflict" : $"{IndexStatus}{WorkingStatus}";
}

/// <summary>Describes a registered worktree without inferring that it is safe to remove or reuse.</summary>
public sealed record WorktreeObservation(string Path, string Branch, bool Locked, bool Prunable);
