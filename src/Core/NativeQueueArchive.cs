// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace GeurtsGameForge.GitFlow;

/// <summary>Displays former native tasks and history from stable copies without loading a scheduler or writing original SQLite files.</summary>
public sealed class NativeQueueArchive(string dataDirectory)
{
    private string? _copy;
    public string Source => Path.Combine(dataDirectory, "Queue", "queue.sqlite3");
    public string Status { get; private set; } = "Former native storage is preserved. Read archive explicitly; no scheduler is loaded.";

    /// <summary>Copies a stable database and its journals; all SQLite activity occurs against the copy.</summary>
    public ExistingQueueRequest[] Read()
    {
        if (!File.Exists(Source)) { Status = "No former native database exists. No native database was created."; return []; }
        var paths = new[] { Source, Source + "-wal", Source + "-shm", Source + "-journal" };
        var before = Fingerprints(paths);
        var directory = Path.Combine(Path.GetTempPath(), "gfqa_" + Guid.NewGuid().ToString("N")[..10]);
        if (directory.Length + 60 >= 260) throw new IOException("Select a shorter temporary directory for archive inspection.");
        Directory.CreateDirectory(directory);
        foreach (var path in before.Keys) File.Copy(path, Path.Combine(directory, Path.GetFileName(path)));
        foreach (var pair in before)
        {
            using var copied = File.OpenRead(Path.Combine(directory, Path.GetFileName(pair.Key)));
            if (Convert.ToHexString(SHA256.HashData(copied)) != pair.Value) throw new IOException("Archive bytes changed during copy; original files are preserved.");
        }
        if (!before.OrderBy(pair => pair.Key).SequenceEqual(Fingerprints(paths).OrderBy(pair => pair.Key))) throw new IOException("Former native archive changed during capture. Original files remain intact; close the older app and inspect again.");
        _copy = Path.Combine(directory, Path.GetFileName(Source));
        using var connection = Connect();
        using var version = connection.CreateCommand(); version.CommandText = "PRAGMA user_version";
        var schema = Convert.ToInt32(version.ExecuteScalar());
        if (schema is < 1 or > 4) throw new IOException("Unsupported preserved native schema " + schema + ". No upgrade or recovery was performed.");
        using var command = connection.CreateCommand(); command.CommandText = "SELECT identifier,body FROM tasks ORDER BY identifier";
        using var reader = command.ExecuteReader(); var rows = new List<ExistingQueueRequest>();
        while (reader.Read())
        {
            using var document = JsonDocument.Parse(reader.GetString(1)); var value = document.RootElement;
            rows.Add(new(reader.GetString(0), Text(value, "Title"), Text(value, "State"), "Preserved native record", Source, "Former native task; execution retired.\n" + JsonSerializer.Serialize(Redact(value), new JsonSerializerOptions { WriteIndented = true })));
        }
        Status = $"Read-only archive · {rows.Count} preserved native tasks · schema {schema}\nOriginal: {Source}\nObservation copy: {_copy}\nPending/active records remain as recorded; they are not cancelled, submitted elsewhere or resumed. Explicit owner recovery/mapping is required for continuation.";
        return rows.ToArray();
    }

    /// <summary>Pages all retained task, attempt, result, event, approval and review records from the copied database.</summary>
    public string History(string identifier, int page)
    {
        using var connection = Connect(); var results = new List<object>();
        foreach (var table in new[] { "attempts", "operations", "processes", "results", "events", "agent_runs", "agent_approvals", "agent_events", "review_records" })
        {
            using var exists = connection.CreateCommand(); exists.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name=$name"; exists.Parameters.AddWithValue("$name", table);
            if (Convert.ToInt32(exists.ExecuteScalar()) == 0) continue;
            using var command = connection.CreateCommand();
            var condition = table == "attempts" || table == "events" || table == "review_records" ? "task=$id" : "attempt IN (SELECT identifier FROM attempts WHERE task=$id)";
            command.CommandText = $"SELECT * FROM {table} WHERE {condition} ORDER BY rowid LIMIT 100 OFFSET $offset";
            command.Parameters.AddWithValue("$id", identifier); command.Parameters.AddWithValue("$offset", Math.Max(0, page) * 100);
            using var reader = command.ExecuteReader(); var values = new List<Dictionary<string, object?>>();
            while (reader.Read())
            {
                var row = new Dictionary<string, object?>();
                for (var index = 0; index < reader.FieldCount; index++)
                {
                    var value = reader.IsDBNull(index) ? null : reader.GetValue(index);
                    if (value is string text)
                    {
                        try { using var document = JsonDocument.Parse(text); value = Redact(document.RootElement); }
                        catch (JsonException) { value = DiagnosticLog.Redact(text); }
                    }
                    row[reader.GetName(index)] = value;
                }
                values.Add(row);
            }
            results.Add(new { table, page = page + 1, maximumRowsThisPage = 100, rows = values });
        }
        return JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Reads former diagnostic preferences without changing controls or upgrading storage.</summary>
    public CodexSettings? ReadCodexSettings()
    {
        if (_copy is null) return null;
        using var connection = Connect(); using var command = connection.CreateCommand(); command.CommandText = "SELECT value FROM controls WHERE name='codex_settings'";
        return command.ExecuteScalar() is string { Length: > 0 } text ? JsonSerializer.Deserialize<CodexSettings>(text) : null;
    }

    /// <summary>Opens only the observation copy in read-only/query-only mode.</summary>
    private SqliteConnection Connect()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = _copy ?? throw new IOException("Read the archive first."), Mode = SqliteOpenMode.ReadOnly, Cache = SqliteCacheMode.Private, Pooling = false }.ToString());
        connection.Open(); using var command = connection.CreateCommand(); command.CommandText = "PRAGMA query_only=ON"; command.ExecuteNonQuery(); return connection;
    }

    /// <summary>Hashes ordinary source files without opening SQLite or writing adjacent shared-memory/journal metadata.</summary>
    private static Dictionary<string, string> Fingerprints(string[] paths)
    {
        var values = new Dictionary<string, string>();
        foreach (var path in paths)
        {
            RepositoryOperations.RejectLinks(path); if (!File.Exists(path)) continue;
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            values[path] = Convert.ToHexString(SHA256.HashData(stream));
        }
        return values;
    }

    /// <summary>Redacts credential fields and decoded credential forms from display while preserving original bytes.</summary>
    private static object? Redact(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => value.EnumerateObject().GroupBy(property => property.Name).ToDictionary(group => group.Key, group => System.Text.RegularExpressions.Regex.IsMatch(group.Key, "(?i)(password|token|secret|authorization|api.?key|credential)") ? (object?)"[REDACTED]" : Redact(group.First().Value)),
        JsonValueKind.Array => value.EnumerateArray().Select(Redact).ToArray(),
        JsonValueKind.String => DiagnosticLog.Redact(value.GetString() ?? ""),
        _ => value.Clone()
    };

    /// <summary>Reads one known display field without changing the persisted task body.</summary>
    private static string Text(JsonElement value, string name) => value.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String ? DiagnosticLog.Redact(property.GetString() ?? "") : "Unknown";
}
