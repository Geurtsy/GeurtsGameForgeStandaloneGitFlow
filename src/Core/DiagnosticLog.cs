// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Captures a redacted operation event, retaining timestamps, duration, identity and actual outcome.</summary>
public sealed record DiagnosticEvent(DateTimeOffset Timestamp, string Level, string Operation,
    string Message, string? Repository = null, int? ExitCode = null, long? DurationMilliseconds = null)
{
    public string Display => $"{Timestamp:yyyy-MM-dd HH:mm:ss zzz} [{Level}] {Operation}" +
        (Repository is null ? "" : $" [{Repository}]") +
        (ExitCode is null ? "" : $" exit={ExitCode}") +
        (DurationMilliseconds is null ? "" : $" {DurationMilliseconds}ms") + $"  {Message}";
}

/// <summary>Persists bounded, redacted JSONL history and supplies the same events to the desktop console.</summary>
public sealed class DiagnosticLog
{
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly Queue<DiagnosticEvent> _recent = new();
    private static readonly Regex _credentials = new(
        @"(?i)(?:https?://)[^\s/@]+(?::[^\s/@]*)?@|\b(?:gh[pousr]_[A-Za-z0-9_]+|github_pat_[A-Za-z0-9_]+|sk-[A-Za-z0-9_-]{10,})\b|(?:bearer\s+|(?:token|password|authorization|api[_-]?key|secret)\s*[=:]\s*)[^\s,;""}]+|[?&](?:access_token|token|key|sig)=[^\s&#]+",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));
    public event Action<DiagnosticEvent>? Appended;
    public string? PersistenceFailure { get; private set; }

    /// <summary>Loads the latest bounded history without treating malformed log lines as valid events.</summary>
    public DiagnosticLog(string dataDirectory)
    {
        _directory = Path.Combine(dataDirectory, "Logs");
        Directory.CreateDirectory(_directory);
        foreach (var path in Directory.EnumerateFiles(_directory, "*.jsonl").OrderDescending().Take(2).Reverse())
        {
            foreach (var line in File.ReadLines(path))
            {
                try
                {
                    var value = JsonSerializer.Deserialize<DiagnosticEvent>(line);
                    if (value is not null) Remember(Clean(value));
                }
                catch (JsonException) { PersistenceFailure = "Some historical log lines are damaged; original files were preserved."; }
            }
        }
    }

    /// <summary>Redacts known credential forms before any event reaches a file, subscriber or export.</summary>
    public static string Redact(string value)
    {
        var bounded = value.Length > 65536 ? value[..65536] + " [output omitted]" : value;
        try { return _credentials.Replace(bounded, "[REDACTED]").Replace('\0', ' '); }
        catch (RegexMatchTimeoutException) { return "[Message withheld: redaction exceeded its time budget]"; }
    }

    /// <summary>Serializes actual operation evidence and independently exposes logging failures.</summary>
    public void Write(string level, string operation, string message, string? repository = null,
        int? exitCode = null, long? durationMilliseconds = null)
    {
        var value = Clean(new DiagnosticEvent(DateTimeOffset.Now, level, operation, message, repository, exitCode, durationMilliseconds));
        lock (_gate)
        {
            Remember(value);
            try
            {
                // Rotate by size, preserving previous chunks rather than deleting diagnostic history.
                var path = Path.Combine(_directory, $"{DateTime.UtcNow:yyyy-MM-dd}.jsonl");
                if (File.Exists(path) && new FileInfo(path).Length > 4 * 1024 * 1024)
                    File.Move(path, Path.Combine(_directory, $"{DateTime.UtcNow:yyyy-MM-dd-HHmmss}-{Guid.NewGuid():N}.jsonl"));
                File.AppendAllText(path, JsonSerializer.Serialize(value) + "\r\n");
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                PersistenceFailure = "Diagnostics could not be saved: " + Redact(exception.Message);
            }
        }
        Appended?.Invoke(value);
    }

    /// <summary>Returns a stable bounded history suitable for filtering without holding the file lock.</summary>
    public IReadOnlyList<DiagnosticEvent> Recent()
    {
        lock (_gate) return _recent.ToArray();
    }

    /// <summary>Exports the selected, already redacted records to a newly selected destination.</summary>
    public static Task ExportAsync(string path, IEnumerable<DiagnosticEvent> events, CancellationToken cancellationToken = default) =>
        File.WriteAllLinesAsync(path, events.Select(value => Clean(value).Display), cancellationToken);

    /// <summary>Applies redaction consistently to every authored text field.</summary>
    private static DiagnosticEvent Clean(DiagnosticEvent value) => value with
    {
        Level = Redact(value.Level), Operation = Redact(value.Operation), Message = Redact(value.Message),
        Repository = value.Repository is null ? null : Redact(value.Repository)
    };

    /// <summary>Caps in-memory console history; durable chunks remain on disk.</summary>
    private void Remember(DiagnosticEvent value)
    {
        _recent.Enqueue(value);
        while (_recent.Count > 500) _recent.Dequeue();
    }
}
