// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GeurtsGameForge.GitFlow;

/// <summary>Exclusively owns one desktop data directory and atomically replaces validated settings.</summary>
public sealed class StateStore : IDisposable
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    private readonly FileStream _ownership;
    private readonly SemaphoreSlim _writeGate = new(1);
    private bool _loadSucceeded;
    private byte[]? _expectedBytes;
    public string DirectoryPath { get; }
    public string StatePath => Path.Combine(DirectoryPath, "settings.json");

    /// <summary>Reuses flushed adjacent-file promotion for small versioned operation and workspace records.</summary>
    internal static async Task WriteDocumentAsync<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, value);
                stream.Flush(true);
            }
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>Acquires local application ownership without touching any Git or queue lock.</summary>
    public StateStore(string directoryPath)
    {
        DirectoryPath = Path.GetFullPath(directoryPath);
        Directory.CreateDirectory(DirectoryPath);
        _ownership = new FileStream(Path.Combine(DirectoryPath, "desktop.lock"), FileMode.OpenOrCreate,
            FileAccess.ReadWrite, FileShare.None);
    }

    /// <summary>Loads existing records; malformed or future records are preserved and block further writes.</summary>
    public ApplicationState Load()
    {
        _loadSucceeded = false;
        ApplicationState state;
        try
        {
            _expectedBytes = File.Exists(StatePath) ? File.ReadAllBytes(StatePath) : null;
            state = _expectedBytes is not null
                ? JsonSerializer.Deserialize<ApplicationState>(_expectedBytes, _jsonOptions)
                    ?? throw new InvalidDataException("Settings contain no application state.")
                : new ApplicationState();
            Validate(state);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Settings are damaged. Preserve settings.json and settings.json.backup for recovery.", exception);
        }
        _loadSucceeded = true;
        return state;
    }

    /// <summary>Flushes an adjacent temporary file before atomic promotion, retaining the previous valid record.</summary>
    public async Task SaveAsync(ApplicationState state, CancellationToken cancellationToken = default)
    {
        if (!_loadSucceeded)
            throw new InvalidOperationException("Settings were not loaded successfully. Existing records will not be overwritten.");
        Validate(state);
        await _writeGate.WaitAsync(cancellationToken);
        var temporary = StatePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await JsonSerializer.SerializeAsync(stream, state, _jsonOptions, cancellationToken);
                await stream.WriteAsync("\r\n"u8.ToArray(), cancellationToken);
                stream.Flush(true);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var currentBytes = File.Exists(StatePath) ? File.ReadAllBytes(StatePath) : null;
            if ((_expectedBytes is null) != (currentBytes is null) ||
                (_expectedBytes is not null && !currentBytes!.SequenceEqual(_expectedBytes)))
                throw new IOException("Settings changed outside this desktop instance. Close and inspect the original file before retrying.");
            var promotedBytes = File.ReadAllBytes(temporary);
            if (File.Exists(StatePath))
                File.Replace(temporary, StatePath, StatePath + ".backup");
            else
                File.Move(temporary, StatePath);
            _expectedBytes = promotedBytes;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
            _writeGate.Release();
        }
    }

    /// <summary>Checks supported schema and identities while leaving missing repository folders recoverable.</summary>
    private static void Validate(ApplicationState state)
    {
        if (state.SchemaVersion != 1 || state.Repositories is null || state.Preferences is null)
            throw new InvalidDataException("Unsupported desktop settings schema; preserve the existing file.");
        state.Preferences.Validate();
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        foreach (var repository in state.Repositories)
        {
            if (repository is null || string.IsNullOrWhiteSpace(repository.Identifier) ||
                !identifiers.Add(repository.Identifier) || string.IsNullOrWhiteSpace(repository.Name) ||
                string.IsNullOrWhiteSpace(repository.Path) || !Path.IsPathFullyQualified(repository.Path) ||
                !paths.Add(Path.TrimEndingDirectorySeparator(repository.Path)))
                throw new InvalidDataException("Invalid or duplicate repository registration. Preserve settings.json for recovery.");
        }
        if (state.SelectedRepositoryIdentifier is not null && !identifiers.Contains(state.SelectedRepositoryIdentifier))
            throw new InvalidDataException("The selected repository is not registered. Preserve settings.json for recovery.");
    }

    /// <summary>Releases only this desktop instance's local settings ownership.</summary>
    public void Dispose()
    {
        _ownership.Dispose();
        _writeGate.Dispose();
    }
}
