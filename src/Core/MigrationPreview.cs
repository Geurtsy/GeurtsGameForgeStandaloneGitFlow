// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GeurtsGameForge.GitFlow;

/// <summary>Describes one GitFlowQueue schema-1 request exported as inert JSON, never an activated native task.</summary>
public sealed record MigrationRecord(string Identifier, string Title, string Summary, string State, string BaseCommit,
    string[] Dependencies, string[] UnknownFields, int Attempts, string RedactedOriginal, string[] Blockers);

/// <summary>Captures provenance and byte identity of isolated exported requests separately from the active queue.</summary>
public sealed record MigrationSnapshot(string SourceDirectory, string SnapshotIdentity, string Format, string Owner,
    DateTimeOffset CapturedAt, MigrationRecord[] Records, string[] Issues);

/// <summary>Previews the discovered Git-backed request format and rehearses only into isolated copies; no cutover API exists.</summary>
public static class MigrationPreview
{
    internal static Action? TestAfterDraft;
    private static readonly HashSet<string> KnownFields = ["schema", "id", "source", "base", "title", "summary", "size", "dependencies", "submitted_utc", "state", "attempts", "capture", "diagnostic", "receipt", "main_commit", "workspace", "repair", "error", "updated_utc"];

    /// <summary>Reads bounded flat copied request JSON without opening legacy databases or contacting Git remotes.</summary>
    public static MigrationSnapshot Read(string directory)
    {
        if (!Directory.Exists(directory)) throw new IOException("Format unavailable; live migration not verified. Select an isolated export directory.");
        var information = new DirectoryInfo(directory);
        if ((information.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Migration preview refuses reparse directories.");
        var paths = Directory.GetFiles(directory, "*.json").Order(StringComparer.Ordinal).ToArray();
        if (paths.Length is 0 or > 1000) throw new InvalidDataException("Format unavailable or snapshot exceeds 1000 request files.");
        var records = new List<MigrationRecord>(); var fingerprints = new List<string>(); var issues = new List<string>(); long totalBytes = 0;
        foreach (var path in paths)
        {
            var file = new FileInfo(path);
            if (file.Length > 1024 * 1024 || (file.Attributes & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("Oversized or linked migration source.");
            totalBytes += file.Length; if (totalBytes > 32 * 1024 * 1024) throw new InvalidDataException("Preview exceeds the 32 MiB export limit; use a complete bounded supported export.");
            var bytes = File.ReadAllBytes(path);
            var text = new System.Text.UTF8Encoding(false, true).GetString(bytes.AsSpan(bytes.AsSpan().StartsWith(new byte[] { 239, 187, 191 }) ? 3 : 0));
            fingerprints.Add(file.Name + "\n" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)));
            using var document = JsonDocument.Parse(text); var root = document.RootElement;
            var redactedOriginal = JsonSerializer.Serialize(RedactElement(root));
            if (!root.TryGetProperty("schema", out var schema) || schema.GetInt32() != 1 || !root.TryGetProperty("id", out var identifier))
            { issues.Add(file.Name + ": unsupported format; retained outside native queue"); continue; }
            var blockers = new List<string>();
            var identity = identifier.GetString() ?? "";
            var state = root.TryGetProperty("state", out var stateValue) ? stateValue.GetString() ?? "" : "Unknown";
            if (!Regex.IsMatch(identity, "^request_[a-f0-9]{40}$")) blockers.Add("Unsupported request identifier");
            if (state is not ("queued" or "preparing" or "validating" or "validation_failed" or "blocked" or "published" or "integrated")) blockers.Add("Unknown state: unmapped blocker");
            if (DiagnosticLog.Redact(text) != text || redactedOriginal.Contains("[REDACTED]", StringComparison.Ordinal)) blockers.Add("Credential-like content: conversion prohibited; redacted preview only");
            var unknown = root.EnumerateObject().Select(property => property.Name).Where(name => !KnownFields.Contains(name)).ToArray();
            if (unknown.Length > 0) blockers.Add("Unknown fields retained in redacted original; explicit mapping required");
            var dependencies = root.TryGetProperty("dependencies", out var dependencyValue) ? dependencyValue.EnumerateArray().Select(item => item.GetString() ?? "").ToArray() : [];
            string Value(string name) => root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";
            records.Add(new(DiagnosticLog.Redact(identity), DiagnosticLog.Redact(Value("title")), DiagnosticLog.Redact(Value("summary")), DiagnosticLog.Redact(state), DiagnosticLog.Redact(Value("base")), dependencies.Select(DiagnosticLog.Redact).ToArray(), unknown.Select(DiagnosticLog.Redact).ToArray(),
                root.TryGetProperty("attempts", out var attempts) && attempts.ValueKind == JsonValueKind.Array ? attempts.GetArrayLength() : 0, redactedOriginal, blockers.ToArray()));
        }
        if (records.GroupBy(record => record.Identifier).Any(group => group.Count() > 1)) issues.Add("Duplicate identifiers conflict; duplicate titles alone do not.");
        foreach (var record in records)
            foreach (var dependency in record.Dependencies)
                if (!records.Any(other => other.Identifier == dependency)) issues.Add(record.Identifier + ": missing dependency " + dependency);
        if (records.Select(record => record.Identifier).Distinct().Count() == records.Count)
        {
            var graph = records.ToDictionary(record => record.Identifier); var visited = new HashSet<string>(); var visiting = new HashSet<string>();
            void Visit(string identifier)
            {
                if (visiting.Contains(identifier)) { issues.Add("Dependency cycle: mapping blocked"); return; }
                if (!visited.Add(identifier) || !graph.TryGetValue(identifier, out var record)) return;
                visiting.Add(identifier); foreach (var dependency in record.Dependencies) Visit(dependency); visiting.Remove(identifier);
            }
            foreach (var record in records) Visit(record.Identifier);
        }
        issues.Add("Live migration not verified. Authoritative runner/lease and remote records are unverified. Every converted record remains a non-executable implementation draft; legacy outcomes/attempts stay external evidence.");
        return new(Path.GetFullPath(directory), OperationJournal.Digest(string.Join('\n', fingerprints)), "GitFlowQueue.py schema 1 request.json (source 0.6.1; Git-backed refs export)", "Legacy publisher retains authority; not acquired", DateTimeOffset.UtcNow, records.ToArray(), issues.ToArray());
    }

    /// <summary>Redacts decoded JSON values and credential-named fields before preview/export, including escaped text.</summary>
    private static object? RedactElement(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().ToDictionary(property => DiagnosticLog.Redact(property.Name), property => Regex.IsMatch(property.Name, "(?i)(password|token|secret|authorization|api.?key|credential)") ? (object?)"[REDACTED]" : RedactElement(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().Select(RedactElement).ToArray(),
        JsonValueKind.String => DiagnosticLog.Redact(element.GetString() ?? ""),
        JsonValueKind.Number => element.Clone(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    /// <summary>Rejects changed exports before any rehearsal and preserves snapshot identity on repeated previews.</summary>
    public static void VerifyUnchanged(MigrationSnapshot preview)
    { if (Read(preview.SourceDirectory).SnapshotIdentity != preview.SnapshotIdentity) throw new IOException("Source changed after capture; preview invalidated."); }

    /// <summary>Imports eligible mappings into a disposable staging queue and tests consistent backup/restore without touching active state.</summary>
    public static QueueStore Rehearse(MigrationSnapshot preview, string stagingDirectory, RepositoryIdentity fixtureRepository, string activeDatabase)
    {
        VerifyUnchanged(preview);
        if (Path.GetFullPath(Path.Combine(stagingDirectory, "queue.sqlite3")).Equals(Path.GetFullPath(activeDatabase), StringComparison.OrdinalIgnoreCase)) throw new IOException("Active-queue import is unavailable.");
        if (preview.Records.Length == 0 || preview.Records.GroupBy(record => record.Identifier).Any(group => group.Count() > 1) || preview.Records.Any(record => record.Blockers.Length > 0) || preview.Issues.Any(issue => issue.Contains("missing dependency", StringComparison.Ordinal) || issue.Contains("cycle", StringComparison.Ordinal) || issue.Contains("unsupported format", StringComparison.Ordinal))) throw new InvalidDataException("Resolve unsupported/conflicting records before conversion; source retained.");
        var marker = Path.Combine(stagingDirectory, "rehearsal.json");
        if (Directory.Exists(stagingDirectory) && (!File.Exists(marker) || File.ReadAllText(marker) != preview.SnapshotIdentity)) throw new IOException("Staging directory belongs to another rehearsal; preserve it.");
        Directory.CreateDirectory(stagingDirectory); File.WriteAllText(marker, preview.SnapshotIdentity);
        var store = new QueueStore(stagingDirectory);
        foreach (var record in preview.Records)
        {
            store.Create(new(record.Identifier, "migration_" + record.Identifier, "implementation", record.Title, record.Summary,
                "Revalidate legacy evidence and future integration policy; live execution unavailable", fixtureRepository, record.BaseCommit));
            TestAfterDraft?.Invoke();
        }
        var ordered = new List<MigrationRecord>(); var completed = new HashSet<string>();
        void Order(MigrationRecord record)
        {
            if (!completed.Add(record.Identifier)) return;
            foreach (var identifier in record.Dependencies) Order(preview.Records.Single(predecessor => predecessor.Identifier == identifier));
            ordered.Add(record);
        }
        foreach (var record in preview.Records) Order(record);
        foreach (var record in ordered)
        {
            var task = store.Task(record.Identifier);
            var dependencies = record.Dependencies.Select(identifier => new QueueDependency(identifier, store.Task(identifier).Revision)).ToArray();
            if (!(task.Dependencies ?? []).SequenceEqual(dependencies)) store.Amend(task with { Dependencies = dependencies }, task.RecordVersion);
        }
        // Preserve full redacted legacy history as inert evidence, not fabricated native attempts or successes.
        StateStore.WriteDocumentAsync(Path.Combine(stagingDirectory, "preview.json"), preview).GetAwaiter().GetResult();
        var backup = Path.Combine(stagingDirectory, "verified.backup");
        if (!File.Exists(backup)) store.Backup(backup);
        var restoredDirectory = stagingDirectory + "_restore";
        var restored = Directory.Exists(restoredDirectory) ? new QueueStore(restoredDirectory) : QueueStore.RestoreCopy(backup, restoredDirectory);
        if (!restored.Tasks().Select(task => task.Identifier).Order().SequenceEqual(store.Tasks().Select(task => task.Identifier).Order())) throw new IOException("Rehearsal restore identity mismatch; preserve evidence.");
        VerifyUnchanged(preview); return store;
    }
}
