// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Owns short FULL-durability SQLite transactions, revision guards and append-only queue history.</summary>
public sealed partial class QueueStore
{
    public const int SchemaVersion = 4;
    public string DatabasePath { get; }
    public string EngineVersion { get; private set; } = "";
    private readonly object _synchronization = new();
    internal int? TestMaximumPages;

    /// <summary>Creates a native queue or validates an existing store without replacing damaged or future data.</summary>
    public QueueStore(string directory, OperationJournal? migrationCoordinator = null)
    {
        ValidateLocation(directory);
        Directory.CreateDirectory(directory);
        DatabasePath = Path.Combine(Path.GetFullPath(directory), "queue.sqlite3");
        var existed = File.Exists(DatabasePath);
        var version = 0;
        if (existed)
        {
            using var inspection = Connect(true);
            version = Convert.ToInt32(Scalar(inspection, "PRAGMA user_version"));
            if (version is not (1 or 2 or 3 or SchemaVersion)) throw new InvalidDataException("Unknown native queue schema; preserve the database. Writes refused.");
            if ((string?)Scalar(inspection, "PRAGMA quick_check") != "ok") throw new InvalidDataException("Queue is corrupt; preserve database and evidence.");
            if (version == SchemaVersion)
            {
                if ((string?)Scalar(inspection, "PRAGMA journal_mode") != "delete") throw new InvalidDataException("Unexpected queue journalling mode; preserve for inspection.");
                if (Convert.ToInt32(Scalar(inspection, "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name IN ('tasks','dependencies','attempts','operations','processes','results','active','events','controls','repository_controls','agent_runs','agent_approvals','agent_events','review_records')")) != 14) throw new InvalidDataException("Incomplete native schema; writes refused.");
                EngineVersion = (string)Scalar(inspection, "SELECT sqlite_version()")!;
                return;
            }
        }
        using var exclusive = new FileStream(Path.Combine(directory, "schema.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var migrationOwnership = version is 1 or 2 or 3 ? (migrationCoordinator ?? new OperationJournal()).AcquireRunner() : null;
        if (version is 1 or 2 or 3)
        {
            if ((migrationCoordinator ?? new OperationJournal()).Pending() is not null) throw new IOException("Reconcile shared execution before native schema migration.");
            using (var inspection = Connect(true)) if (Scalar(inspection, "SELECT attempt FROM active") is not null) throw new IOException("Native schema has unfinished execution; preserve and reconcile before upgrade.");
            var backup = DatabasePath + ".schema" + version + "_" + Guid.NewGuid().ToString("N") + ".backup";
            Backup(backup);
        }
        using var connection = Connect();
        EngineVersion = (string)Scalar(connection, "SELECT sqlite_version()")!;
        // DELETE journalling deliberately avoids WAL sidecar-copy and WAL-reset compatibility concerns.
        if ((string?)Scalar(connection, "PRAGMA journal_mode=DELETE") != "delete") throw new IOException("Queue journal mode unavailable.");
        using var transaction = connection.BeginTransaction(deferred: false);
        Execute(connection, """
            CREATE TABLE IF NOT EXISTS tasks(identifier TEXT PRIMARY KEY, request TEXT NOT NULL UNIQUE, repository TEXT NOT NULL, version INTEGER NOT NULL, body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS dependencies(successor TEXT NOT NULL REFERENCES tasks(identifier), predecessor TEXT NOT NULL REFERENCES tasks(identifier), revision INTEGER NOT NULL, outcome TEXT NOT NULL CHECK(outcome='SUCCEEDED'), PRIMARY KEY(successor,predecessor), CHECK(successor<>predecessor));
            CREATE TABLE IF NOT EXISTS attempts(identifier TEXT PRIMARY KEY, task TEXT NOT NULL REFERENCES tasks(identifier), number INTEGER NOT NULL, body TEXT NOT NULL, UNIQUE(task,number));
            CREATE TABLE IF NOT EXISTS operations(identifier TEXT PRIMARY KEY, attempt TEXT NOT NULL UNIQUE REFERENCES attempts(identifier), intent TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS processes(sequence INTEGER PRIMARY KEY AUTOINCREMENT, attempt TEXT NOT NULL REFERENCES attempts(identifier), body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS results(attempt TEXT PRIMARY KEY REFERENCES attempts(identifier), outcome TEXT NOT NULL, reason TEXT NOT NULL, evidence TEXT NOT NULL, ended TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS active(slot INTEGER PRIMARY KEY CHECK(slot=1), attempt TEXT NOT NULL UNIQUE REFERENCES attempts(identifier), owner TEXT NOT NULL, generation INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS events(sequence INTEGER PRIMARY KEY AUTOINCREMENT, task TEXT NOT NULL, attempt TEXT NOT NULL, previous TEXT NOT NULL, state TEXT NOT NULL, stage TEXT NOT NULL, reason TEXT NOT NULL, actor TEXT NOT NULL, generation INTEGER NOT NULL, time TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS controls(name TEXT PRIMARY KEY, value TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS repository_controls(repository TEXT PRIMARY KEY, paused INTEGER NOT NULL CHECK(paused IN (0,1)));
            CREATE TABLE IF NOT EXISTS agent_runs(attempt TEXT PRIMARY KEY REFERENCES attempts(identifier), body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS agent_approvals(identifier TEXT PRIMARY KEY, attempt TEXT NOT NULL REFERENCES attempts(identifier), body TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS agent_events(sequence INTEGER PRIMARY KEY AUTOINCREMENT, attempt TEXT NOT NULL REFERENCES attempts(identifier), kind TEXT NOT NULL, body TEXT NOT NULL, time TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP);
            CREATE TABLE IF NOT EXISTS review_records(sequence INTEGER PRIMARY KEY AUTOINCREMENT, identifier TEXT NOT NULL, kind TEXT NOT NULL, task TEXT NOT NULL, body TEXT NOT NULL, digest TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS review_records_identity ON review_records(kind,identifier,sequence);
            CREATE TRIGGER IF NOT EXISTS review_records_immutable_update BEFORE UPDATE ON review_records BEGIN SELECT RAISE(ABORT,'Review evidence is immutable'); END;
            CREATE TRIGGER IF NOT EXISTS review_records_immutable_delete BEFORE DELETE ON review_records BEGIN SELECT RAISE(ABORT,'Review evidence is immutable'); END;
            CREATE TRIGGER IF NOT EXISTS agent_events_immutable_update BEFORE UPDATE ON agent_events BEGIN SELECT RAISE(ABORT,'Agent history is immutable'); END;
            CREATE TRIGGER IF NOT EXISTS agent_events_immutable_delete BEFORE DELETE ON agent_events BEGIN SELECT RAISE(ABORT,'Agent history is immutable'); END;
            CREATE TRIGGER IF NOT EXISTS attempts_immutable_update BEFORE UPDATE ON attempts BEGIN SELECT RAISE(ABORT,'Attempts are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS attempts_immutable_delete BEFORE DELETE ON attempts BEGIN SELECT RAISE(ABORT,'Attempts are immutable'); END;
            CREATE TRIGGER IF NOT EXISTS events_immutable_update BEFORE UPDATE ON events BEGIN SELECT RAISE(ABORT,'History is immutable'); END;
            CREATE TRIGGER IF NOT EXISTS events_immutable_delete BEFORE DELETE ON events BEGIN SELECT RAISE(ABORT,'History is immutable'); END;
            CREATE INDEX IF NOT EXISTS events_task_sequence ON events(task,sequence);
            INSERT OR IGNORE INTO controls VALUES('paused','true'),('startup_hold','true'),('generation','0'),('barrier',''),('sequence','0'),('owner',''),('owner_process',''),('last_observation',''),('codex_settings','');
            PRAGMA user_version=4;
            """, transaction);
        if (version is 1 or 2 or 3) Event(connection, transaction, "", "", "SCHEMA_" + version, "SCHEMA_4", "Migration", "Verified consistent backup retained; recovery required", "schema", 0);
        transaction.Commit();
    }

    /// <summary>Rejects repository, remote, removable, reparse and recognised sync locations for active queue state.</summary>
    public static void ValidateLocation(string directory)
    {
        var full = Path.GetFullPath(directory);
        if (full.Length > 170 || full.StartsWith(@"\\", StringComparison.Ordinal)) throw new IOException("Queue requires a short local fixed-drive path.");
        if (OperatingSystem.IsWindows() && new DriveInfo(Path.GetPathRoot(full)!).DriveType != DriveType.Fixed) throw new IOException("Queue storage requires a fixed local drive.");
        for (var parent = new DirectoryInfo(full); parent is not null; parent = parent.Parent)
        {
            if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Queue storage cannot traverse links or sync placeholders.");
            if (File.Exists(Path.Combine(parent.FullName, ".git")) || Directory.Exists(Path.Combine(parent.FullName, ".git")) || parent.Name == ".git") throw new IOException("Keep the queue outside Git repositories.");
            if (new[] { "OneDrive", "Dropbox", "Google Drive", "iCloudDrive" }.Any(name => parent.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))) throw new IOException("Keep queue storage outside cloud-synchronised folders.");
        }
    }

    /// <summary>Opens bounded connections and verifies foreign keys and FULL synchronization every time.</summary>
    private SqliteConnection Connect(bool readOnly = false)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DatabasePath, Mode = readOnly ? SqliteOpenMode.ReadOnly : SqliteOpenMode.ReadWriteCreate, Pooling = false, DefaultTimeout = 2 }.ToString());
        connection.Open();
        Execute(connection, "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=2000; PRAGMA synchronous=FULL;");
        if (!readOnly && TestMaximumPages is int pages) Scalar(connection, "PRAGMA max_page_count=" + pages);
        if (Convert.ToInt32(Scalar(connection, "PRAGMA foreign_keys")) != 1 || Convert.ToInt32(Scalar(connection, "PRAGMA synchronous")) != 2)
        { connection.Dispose(); throw new IOException("Required SQLite durability or foreign-key enforcement unavailable."); }
        return connection;
    }

    /// <summary>Executes parameterised SQL within the caller's short transaction.</summary>
    private static void Execute(SqliteConnection connection, string sql, SqliteTransaction? transaction = null, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, sql, transaction, parameters); command.ExecuteNonQuery();
    }

    /// <summary>Constructs commands without interpolating imported or user-authored text into SQL.</summary>
    private static SqliteCommand Command(SqliteConnection connection, string sql, SqliteTransaction? transaction, params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand(); command.CommandText = sql; command.Transaction = transaction;
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value ?? DBNull.Value);
        return command;
    }

    /// <summary>Reads a scalar from a scoped transaction.</summary>
    private static object? Scalar(SqliteConnection connection, string sql, SqliteTransaction? transaction = null, params (string Name, object? Value)[] parameters)
    { using var command = Command(connection, sql, transaction, parameters); return command.ExecuteScalar(); }

    /// <summary>Serialises one immutable record at the persistence boundary.</summary>
    private static string Encode<T>(T value) => JsonSerializer.Serialize(value);

    /// <summary>Refuses malformed stored records instead of manufacturing empty data.</summary>
    private static T Decode<T>(string value) => JsonSerializer.Deserialize<T>(value) ?? throw new InvalidDataException("Damaged queue record.");

    /// <summary>Reads tasks in stable submission order; the UI applies bounded paging.</summary>
    public IReadOnlyList<QueueTask> Tasks()
    { using var connection = Connect(true); return ReadTasks(connection, null); }

    /// <summary>Reads task rows while preserving the active transaction's snapshot.</summary>
    private static List<QueueTask> ReadTasks(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = Command(connection, "SELECT body FROM tasks ORDER BY rowid", transaction);
        using var reader = command.ExecuteReader(); var tasks = new List<QueueTask>();
        while (reader.Read()) tasks.Add(Decode<QueueTask>(reader.GetString(0)));
        return tasks;
    }

    /// <summary>Returns one exact task or an actionable missing-record failure.</summary>
    public QueueTask Task(string identifier) => Tasks().SingleOrDefault(value => value.Identifier == identifier) ?? throw new InvalidDataException("Task unavailable.");

    /// <summary>Commits one change and its audit together; failed persistence never publishes a saved result.</summary>
    private T Write<T>(Func<SqliteConnection, SqliteTransaction, T> action)
    {
        lock (_synchronization)
        {
            using var connection = Connect(); using var transaction = connection.BeginTransaction(deferred: false);
            var result = action(connection, transaction); transaction.Commit(); return result;
        }
    }

    /// <summary>Creates one draft per request identifier; a conflicting repeated request is rejected.</summary>
    public QueueTask Create(QueueTask task) => Write((connection, transaction) =>
    {
        ValidateText(task);
        var prior = Scalar(connection, "SELECT body FROM tasks WHERE request=$request", transaction, ("$request", task.RequestIdentifier)) as string;
        if (prior is not null)
        {
            var existing = Decode<QueueTask>(prior);
            if (existing.Identifier != task.Identifier || existing.Title != task.Title || existing.Instructions != task.Instructions || existing.Kind != task.Kind || existing.AcceptanceCriteria != task.AcceptanceCriteria || existing.Repository != task.Repository || existing.BaseRevision != task.BaseRevision || existing.Target != task.Target) throw new InvalidOperationException("Request identifier already binds different content.");
            return existing;
        }
        if (task.State != "DRAFT" || task.Approval is not null || task.AgentConsent is not null) throw new InvalidDataException("New tasks start as unapproved drafts.");
        var now = DateTimeOffset.UtcNow;
        task = task with { Revision = 1, RecordVersion = 1, CreatedAt = now, UpdatedAt = now, Dependencies = [], Sequence = 0, Stage = "Not started", Reason = "", Validation = "Not run", Integration = "Not run" };
        Execute(connection, "INSERT INTO tasks VALUES($identifier,$request,$repository,1,$body)", transaction,
            ("$identifier", task.Identifier), ("$request", task.RequestIdentifier), ("$repository", OperationJournal.Canonical(task.Repository.CommonDirectory)), ("$body", Encode(task)));
        Event(connection, transaction, task.Identifier, "", "", "DRAFT", task.Stage, "Draft saved; no execution permission", "user", 0);
        return task;
    });

    /// <summary>Validates bounded task text as data; no secret-bearing instructions enter storage.</summary>
    private static void ValidateText(QueueTask task)
    {
        if (task.ModelOverride.Length > 200 || task.ReasoningOverride.Length > 80 || DiagnosticLog.Redact(task.ModelOverride) != task.ModelOverride || DiagnosticLog.Redact(task.ReasoningOverride) != task.ReasoningOverride) throw new InvalidDataException("Invalid nonsecret model/reasoning override.");
        if (string.IsNullOrWhiteSpace(task.Identifier) || string.IsNullOrWhiteSpace(task.RequestIdentifier) || string.IsNullOrWhiteSpace(task.Title) || task.Title.Length > 300 || task.Instructions.Length > 32000 || task.AcceptanceCriteria.Length > 16000) throw new InvalidDataException("Task requires identifiers, a title and bounded text.");
        if (task.Kind is not ("inspect" or "prepare_worktree" or "implementation")) throw new InvalidDataException("Unsupported task kind.");
        if (new[] { task.Title, task.Instructions, task.AcceptanceCriteria }.Any(text => DiagnosticLog.Redact(text) != text)) throw new InvalidDataException("Remove credentials from task text before saving.");
    }

    /// <summary>Amends only inactive nonterminal work, invalidating approvals and requiring exact predecessor revisions.</summary>
    public QueueTask Amend(QueueTask proposed, int expectedVersion) => Write((connection, transaction) =>
    {
        ValidateText(proposed);
        var tasks = ReadTasks(connection, transaction);
        var old = tasks.Single(value => value.Identifier == proposed.Identifier);
        if (old.RecordVersion != expectedVersion) throw new InvalidOperationException("Stale task edit; reload before amending.");
        if (old.State is not ("DRAFT" or "QUEUED" or "BLOCKED")) throw new InvalidOperationException("Active and terminal tasks are immutable; use reviewed retry or a new task.");
        if (old.RequestIdentifier != proposed.RequestIdentifier || old.Repository != proposed.Repository || old.Kind != proposed.Kind) throw new InvalidOperationException("Task identity, kind and repository binding are immutable.");
        var revised = proposed with { Revision = old.Revision + 1, RecordVersion = old.RecordVersion + 1, Approval = null, AgentConsent = null, UpdatedAt = DateTimeOffset.UtcNow, State = old.State, Sequence = old.Sequence, CreatedAt = old.CreatedAt, Validation = "Not run", Integration = "Not run", IntegratedCommit = "", IntegrationDestination = "", IntegrationReference = "", Reason = "", Stage = "Amended; approval invalidated" };
        ValidateDependencies(revised, tasks);
        Put(connection, transaction, revised); Dependencies(connection, transaction, revised);
        Event(connection, transaction, revised.Identifier, "", old.State, revised.State, revised.Stage, "Revision amended; dependent revisions require explicit amendment", "user", 0);
        return revised;
    });

    /// <summary>Rejects missing, self, cross-repository, unsupported outcome and cyclic links atomically.</summary>
    private static void ValidateDependencies(QueueTask task, List<QueueTask> tasks)
    {
        var dependencies = task.Dependencies ?? [];
        if (dependencies.Select(value => value.Predecessor).Distinct().Count() != dependencies.Length) throw new InvalidDataException("Duplicate dependency.");
        foreach (var dependency in dependencies)
        {
            var predecessor = tasks.SingleOrDefault(value => value.Identifier == dependency.Predecessor) ?? throw new InvalidDataException("Missing predecessor.");
            if (predecessor.Identifier == task.Identifier || dependency.Revision != predecessor.Revision || dependency.Outcome != "SUCCEEDED" || OperationJournal.Canonical(predecessor.Repository.CommonDirectory) != OperationJournal.Canonical(task.Repository.CommonDirectory)) throw new InvalidDataException("Invalid self, stale, outcome or cross-repository dependency.");
        }
        var graph = tasks.ToDictionary(value => value.Identifier, value => value.Identifier == task.Identifier ? dependencies : value.Dependencies ?? []);
        var visiting = new HashSet<string>(); var visited = new HashSet<string>();
        void Visit(string identifier)
        {
            if (visiting.Contains(identifier)) throw new InvalidDataException("Dependency cycle.");
            if (!visited.Add(identifier)) return;
            visiting.Add(identifier); foreach (var edge in graph[identifier]) Visit(edge.Predecessor); visiting.Remove(identifier);
        }
        foreach (var identifier in graph.Keys) Visit(identifier);
    }

    /// <summary>Replaces a task's validated graph edges within its metadata transaction.</summary>
    private static void Dependencies(SqliteConnection connection, SqliteTransaction transaction, QueueTask task)
    {
        Execute(connection, "DELETE FROM dependencies WHERE successor=$identifier", transaction, ("$identifier", task.Identifier));
        foreach (var edge in task.Dependencies ?? []) Execute(connection, "INSERT INTO dependencies VALUES($successor,$predecessor,$revision,$outcome)", transaction, ("$successor", task.Identifier), ("$predecessor", edge.Predecessor), ("$revision", edge.Revision), ("$outcome", edge.Outcome));
    }

    /// <summary>Submits exactly once without creating a workspace or approving mutation.</summary>
    public QueueTask Submit(string identifier, int expectedVersion) => Write((connection, transaction) =>
    {
        var tasks = ReadTasks(connection, transaction); var old = tasks.Single(value => value.Identifier == identifier);
        if (old.RecordVersion != expectedVersion) throw new InvalidOperationException("Stale submission.");
        if (old.State != "DRAFT") return old;
        ValidateDependencies(old, tasks);
        var sequence = long.Parse(Control(connection, transaction, "sequence")) + 1; SetControl(connection, transaction, "sequence", sequence.ToString());
        var revised = old with { State = "QUEUED", Stage = "Waiting for admission", Sequence = sequence, RecordVersion = old.RecordVersion + 1, UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, revised.State, revised.Stage, "Submitted; dispatch gates still apply", "user", 0); return revised;
    });

    /// <summary>Binds the exact approved Milestone 2 plan to an unstarted task revision.</summary>
    public QueueTask Approve(string identifier, int expectedVersion, GitOperationPlan plan) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.RecordVersion != expectedVersion || old.Kind != "prepare_worktree" || old.State is not ("DRAFT" or "QUEUED" or "BLOCKED") || old.Repository != plan.Repository || plan.Kind != "worktree" || plan.Label != old.Identifier || old.Target != plan.Argument) throw new InvalidOperationException("Stale or incorrectly bound worktree approval.");
        var revised = old with { Approval = plan, RecordVersion = old.RecordVersion + 1, UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, revised.State, "Approval", "Exact workspace/base/configuration approved", "user", 0); return revised;
    });

    /// <summary>Stores metadata with its explicit state version, never an unconditional interface overwrite.</summary>
    private static void Put(SqliteConnection connection, SqliteTransaction transaction, QueueTask task) => Execute(connection, "UPDATE tasks SET version=$version,body=$body WHERE identifier=$identifier", transaction, ("$version", task.RecordVersion), ("$body", Encode(task)), ("$identifier", task.Identifier));

    /// <summary>Appends redacted minimal recovery history in the same transaction as its state update.</summary>
    private static void Event(SqliteConnection connection, SqliteTransaction transaction, string task, string attempt, string previous, string state, string stage, string reason, string actor, long generation)
    {
        // Redaction can intentionally return a different withheld message after its time budget; bound the same observed value once.
        var safeReason = DiagnosticLog.Redact(reason);
        Execute(connection, "INSERT INTO events(task,attempt,previous,state,stage,reason,actor,generation,time) VALUES($task,$attempt,$previous,$state,$stage,$reason,$actor,$generation,$time)", transaction,
            ("$task", task), ("$attempt", attempt), ("$previous", previous), ("$state", state), ("$stage", stage), ("$reason", safeReason[..Math.Min(safeReason.Length, 4000)]), ("$actor", actor), ("$generation", generation), ("$time", DateTimeOffset.UtcNow.ToString("O")));
    }

    /// <summary>Reads a required persisted control rather than inventing safe defaults for damaged state.</summary>
    private static string Control(SqliteConnection connection, SqliteTransaction? transaction, string name) => (string?)Scalar(connection, "SELECT value FROM controls WHERE name=$name", transaction, ("$name", name)) ?? throw new InvalidDataException("Queue control missing.");

    /// <summary>Changes a known control inside a transaction.</summary>
    private static void SetControl(SqliteConnection connection, SqliteTransaction transaction, string name, string value) => Execute(connection, "UPDATE controls SET value=$value WHERE name=$name", transaction, ("$name", name), ("$value", value));

    /// <summary>Reads pause, recovery and owner controls for eligibility and inspection.</summary>
    public string Control(string name) { using var connection = Connect(true); return Control(connection, null, name); }

    /// <summary>Persists global/repository pause with an audit event, synchronised against transactional claims.</summary>
    public void Pause(bool paused, string? repository = null) => Write((connection, transaction) =>
    {
        if (repository is null) SetControl(connection, transaction, "paused", paused ? "true" : "false");
        else Execute(connection, "INSERT INTO repository_controls VALUES($repository,$paused) ON CONFLICT(repository) DO UPDATE SET paused=excluded.paused", transaction, ("$repository", OperationJournal.Canonical(repository)), ("$paused", paused ? 1 : 0));
        Event(connection, transaction, "", "", "", paused ? "PAUSED" : "RESUMED", "Control", repository is null ? "Global control acknowledged" : "Repository control acknowledged", "user", 0); return true;
    });

    /// <summary>Holds startup independently of the saved pause state; no restart grants dispatch permission.</summary>
    public void StartupHold() => Write((connection, transaction) => { SetControl(connection, transaction, "startup_hold", "true"); Event(connection, transaction, "", "", "", "HELD", "Startup", "Reconcile then explicitly resume", "startup", 0); return true; });

    /// <summary>Records ownership only after the caller acquired the shared operating-system dispatch gate.</summary>
    internal long Own(string session, bool resume) => Write((connection, transaction) =>
    {
        if (Control(connection, transaction, "barrier") != "" || Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new InvalidOperationException("Recovery barrier; reconcile outstanding work first.");
        var generation = long.Parse(Control(connection, transaction, "generation")) + 1;
        SetControl(connection, transaction, "generation", generation.ToString());
        SetControl(connection, transaction, "owner", session);
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        SetControl(connection, transaction, "owner_process", current.Id + ":" + current.StartTime.ToUniversalTime().Ticks);
        SetControl(connection, transaction, "last_observation", DateTimeOffset.UtcNow.ToString("O"));
        SetControl(connection, transaction, "startup_hold", resume ? "false" : "true");
        if (resume) SetControl(connection, transaction, "paused", "false");
        Event(connection, transaction, "", "", "", "OWNER", "Ownership", "Local owner acquired; remote authority unverified", session, generation); return generation;
    });

    /// <summary>Computes centrally enforced gates; unsupported agents cannot reach process or workspace creation.</summary>
    public IReadOnlyList<QueueEligibility> Eligibility() => Eligibility(false);
    /// <summary>Allows only an installed executor to request implementation admission; consent remains mandatory.</summary>
    internal IReadOnlyList<QueueEligibility> Eligibility(bool implementationAvailable)
    { using var connection = Connect(true); return Eligibility(connection, null, implementationAvailable); }

    /// <summary>Checks eligibility under the same database snapshot used by admission.</summary>
    private static List<QueueEligibility> Eligibility(SqliteConnection connection, SqliteTransaction? transaction, bool implementationAvailable = false)
    {
        var tasks = ReadTasks(connection, transaction); var byIdentifier = tasks.ToDictionary(task => task.Identifier);
        var global = Control(connection, transaction, "paused") == "true" ? "Global pause" : Control(connection, transaction, "startup_hold") == "true" ? "Startup hold: reconcile and resume" : Control(connection, transaction, "barrier");
        var active = Scalar(connection, "SELECT attempt FROM active", transaction) is not null;
        return tasks.OrderByDescending(task => task.Priority).ThenBy(task => task.Sequence).Select(task =>
        {
            var reason = task.State is not ("QUEUED" or "BLOCKED") ? task.State : task.Kind == "implementation" && !implementationAvailable ? "Execution unavailable: agent adapter is not admitted" : task.Kind == "implementation" && task.AgentConsent is null ? "Exact scoped agent consent required" : task.Kind is not ("inspect" or "prepare_worktree" or "implementation") ? "Unsupported task kind: executor unavailable" : task.State == "BLOCKED" && task.Reason.Length > 0 ? task.Reason : global.Length > 0 ? global : active ? "Runner busy" : task.DueAt > DateTimeOffset.UtcNow ? "Retry backoff / not due" : !Directory.Exists(task.Repository.Root) ? "Drive unavailable" : task.Kind == "prepare_worktree" && task.Approval is null ? "Exact worktree plan approval required" : "";
            if (reason == "" && Convert.ToInt32(Scalar(connection, "SELECT COALESCE((SELECT paused FROM repository_controls WHERE repository=$repository),0)", transaction, ("$repository", OperationJournal.Canonical(task.Repository.CommonDirectory)))) == 1) reason = "Repository pause";
            foreach (var dependency in task.Dependencies ?? [])
            {
                if (!byIdentifier.TryGetValue(dependency.Predecessor, out var prior) || prior.Revision != dependency.Revision || prior.State != "SUCCEEDED" || prior.Kind == "implementation" && prior.Integration != "Integrated")
                { if (reason == "") reason = "Waiting for task " + dependency.Predecessor + " revision " + dependency.Revision; }
            }
            return new QueueEligibility(task, reason == "", reason == "" ? "Eligible" : reason);
        }).ToList();
    }

    /// <summary>Claims one eligible task, freezes consumed revisions and commits operation intent before any launch.</summary>
    internal QueueAttempt? Claim(string identifier, int expectedVersion, string owner, long generation, ApplicationPreferences? preferences = null, string? resolvedBaseCommit = null, bool implementationAvailable = false) => Write((connection, transaction) =>
    {
        if (long.Parse(Control(connection, transaction, "generation")) != generation || Control(connection, transaction, "owner") != owner) throw new InvalidOperationException("Stale owner session/generation.");
        var eligible = Eligibility(connection, transaction, implementationAvailable).Single(value => value.Task.Identifier == identifier);
        if (!eligible.Eligible || eligible.Task.RecordVersion != expectedVersion) return null;
        var task = eligible.Task; var number = Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM attempts WHERE task=$task", transaction, ("$task", identifier))) + 1;
        var attempt = new QueueAttempt(Guid.NewGuid().ToString("N"), identifier, number, task, owner, generation, task.AgentConsent?.Preparation?.Identifier ?? task.Approval?.Identifier ?? Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow, Policy: task.Kind == "implementation" ? "single scoped Codex turn; explicit account/model/usage consent; no integration, commits, downloads, paid fallback or subagents" : "serial_local_v1; no agents; no integration; no downloads; inspection retry max 3", ConsumedDependencies: task.Dependencies ?? [], Preferences: preferences ?? new(), ResolvedBaseCommit: task.AgentConsent?.BaseCommit ?? task.Approval?.BaseCommit ?? resolvedBaseCommit);
        Execute(connection, "INSERT INTO attempts VALUES($identifier,$task,$number,$body)", transaction, ("$identifier", attempt.Identifier), ("$task", identifier), ("$number", number), ("$body", Encode(attempt)));
        Execute(connection, "INSERT INTO operations VALUES($identifier,$attempt,$intent)", transaction, ("$identifier", attempt.OperationIdentifier), ("$attempt", attempt.Identifier), ("$intent", "Captured immutable attempt/approval; dispatch admitted"));
        Execute(connection, "INSERT INTO active VALUES(1,$attempt,$owner,$generation)", transaction, ("$attempt", attempt.Identifier), ("$owner", owner), ("$generation", generation));
        var revised = task with { State = "RUNNING", Stage = "Intent persisted; preparing", RecordVersion = task.RecordVersion + 1, Reason = "", UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, attempt.Identifier, task.State, revised.State, revised.Stage, "Admitted with frozen dependencies and policy", owner, generation); return attempt;
    });

    /// <summary>Records process identity before resuming its suspended primary thread.</summary>
    public void ProcessStarted(QueueAttempt attempt, OwnedProcessEvidence evidence) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        Execute(connection, "INSERT INTO processes(attempt,body) VALUES($attempt,$body)", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(evidence)));
        SetControl(connection, transaction, "last_observation", DateTimeOffset.UtcNow.ToString("O"));
        Event(connection, transaction, attempt.TaskIdentifier, attempt.Identifier, "RUNNING", "RUNNING", "Process dispatch", "Owned job " + evidence.JobName + "; pid " + evidence.ProcessIdentifier + "; start " + evidence.ProcessStartTicks, attempt.Owner, attempt.Generation); return true;
    });

    /// <summary>Rejects late callbacks or writes from a replaced owner or attempt.</summary>
    private static void Guard(SqliteConnection connection, SqliteTransaction transaction, QueueAttempt attempt)
    {
        if ((string?)Scalar(connection, "SELECT attempt FROM active WHERE owner=$owner AND generation=$generation", transaction, ("$owner", attempt.Owner), ("$generation", attempt.Generation)) != attempt.Identifier || long.Parse(Control(connection, transaction, "generation")) != attempt.Generation) throw new InvalidOperationException("Stale attempt/owner callback refused.");
    }

    /// <summary>Publishes a verified result atomically; uncertain results retain the active capacity barrier.</summary>
    public void Finish(QueueAttempt attempt, string outcome, string reason, string evidence, bool recovery = false) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        if (outcome is not ("SUCCEEDED" or "FAILED" or "CANCELLED" or "BLOCKED" or "AWAITING_REVIEW")) throw new InvalidDataException("Unsupported executor outcome.");
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == attempt.TaskIdentifier);
        var revised = old with { State = outcome, Stage = outcome == "AWAITING_REVIEW" ? attempt.ExecutionKind == "review" ? "Review stage complete; inspect retained evidence" : "Implementation returned; inspect actual changes" : outcome == "SUCCEEDED" ? old.Kind == "implementation" ? "Integrated; authoritative destination confirmed" : old.Kind == "inspect" ? "Inspection completed" : "Workspace prepared; asset materialisation not verified" : "Reconciled outcome", Reason = DiagnosticLog.Redact(reason), RecordVersion = old.RecordVersion + 1, UpdatedAt = DateTimeOffset.UtcNow };
        if (old.State == "CANCEL_REQUESTED" && outcome is "SUCCEEDED" or "AWAITING_REVIEW") revised = revised with { Reason = "Cancellation arrived after completion. " + revised.Reason };
        if (outcome == "BLOCKED") SetControl(connection, transaction, "barrier", revised.Reason);
        else
        {
            Execute(connection, "INSERT INTO results VALUES($attempt,$outcome,$reason,$evidence,$ended)", transaction, ("$attempt", attempt.Identifier), ("$outcome", outcome), ("$reason", revised.Reason), ("$evidence", DiagnosticLog.Redact(evidence)), ("$ended", DateTimeOffset.UtcNow.ToString("O")));
            Execute(connection, "DELETE FROM active WHERE attempt=$attempt", transaction, ("$attempt", attempt.Identifier)); SetControl(connection, transaction, "barrier", "");
        }
        Put(connection, transaction, revised); Event(connection, transaction, old.Identifier, attempt.Identifier, old.State, revised.State, revised.Stage, revised.Reason, recovery ? "recovery" : attempt.Owner, attempt.Generation); return true;
    });

    /// <summary>Persists cancellation before signalling the owned executor; inactive cancellation has no side effects.</summary>
    public void Cancel(string identifier) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.State is "SUCCEEDED" or "CANCELLED" or "FAILED" or "AWAITING_REVIEW") return false;
        var active = Scalar(connection, "SELECT attempt FROM active JOIN attempts ON attempts.identifier=active.attempt WHERE attempts.task=$task", transaction, ("$task", identifier)) as string;
        var revised = old with { State = active is null ? "CANCELLED" : "CANCEL_REQUESTED", Stage = active is null ? "Cancelled before admission" : "Cancellation requested; awaiting reconciliation", RecordVersion = old.RecordVersion + 1 };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, active ?? "", old.State, revised.State, revised.Stage, "No rollback implied", "user", 0); return true;
    });

    /// <summary>Offers bounded read-only retry or an explicit reconciled write retry with a new approval.</summary>
    public void Retry(string identifier, bool automatic = false) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        var count = Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM attempts WHERE task=$task", transaction, ("$task", identifier)));
        if (old.State != "FAILED" || (automatic && (old.Kind != "inspect" || !old.Reason.StartsWith("Transient:", StringComparison.Ordinal))) || count >= 3) throw new InvalidOperationException("Retry unavailable: requires known reconciled failure and remaining capped budget.");
        var revised = old with { State = "QUEUED", Stage = "Reviewed retry", Approval = null, AgentConsent = null, RecordVersion = old.RecordVersion + 1, DueAt = DateTimeOffset.UtcNow.AddSeconds(automatic ? Math.Pow(2, count) : 0), Reason = "" };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, revised.State, revised.Stage, automatic ? "Classified read-only transient; capped backoff" : "Explicit retry; write approval invalidated", "retry", 0); return true;
    });

    /// <summary>Retains an identified admission blocker until explicit amendment/recheck, avoiding repeated failing Git scans.</summary>
    public void HoldCandidate(string identifier, int expectedVersion, string reason) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.RecordVersion != expectedVersion || old.State is not ("QUEUED" or "BLOCKED")) return false;
        var revised = old with { State = "BLOCKED", Stage = "Admission held; amend/recheck after resolving cause", Reason = DiagnosticLog.Redact(reason), RecordVersion = old.RecordVersion + 1 };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, revised.State, revised.Stage, revised.Reason, "admission", 0); return true;
    });

    /// <summary>Rechecks a nonactive admission blocker without overriding uncertain effects or preserving stale approval.</summary>
    public void Recheck(string identifier) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.State != "BLOCKED" || Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new InvalidOperationException("Resolve active recovery before rechecking admission.");
        var revised = old with { State = "QUEUED", Approval = null, AgentConsent = null, Reason = "", Stage = "Explicit gate recheck; approval invalidated", RecordVersion = old.RecordVersion + 1 };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, revised.State, revised.Stage, "No recovery override", "user", 0); return true;
    });

    /// <summary>Records a classified read-only transient failure separately before bounded automatic retry.</summary>
    internal void ClassifyTransient(string identifier) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.Kind != "inspect" || old.State != "FAILED") throw new InvalidOperationException("Only known read-only failure can be transient.");
        var revised = old with { Reason = "Transient: short read-only timeout", RecordVersion = old.RecordVersion + 1 };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, old.State, "Failure classification", revised.Reason, "executor", 0); return true;
    });

    /// <summary>Reads immutable attempts and separates outcomes into append-only result records.</summary>
    public IReadOnlyList<QueueAttempt> Attempts(string? task = null)
    {
        using var connection = Connect(true); using var command = Command(connection, "SELECT body FROM attempts WHERE $task IS NULL OR task=$task ORDER BY rowid", null, ("$task", task));
        using var reader = command.ExecuteReader(); var result = new List<QueueAttempt>(); while (reader.Read()) result.Add(Decode<QueueAttempt>(reader.GetString(0))); return result;
    }

    /// <summary>Returns the outstanding admitted attempt, including uncertain recovery barriers.</summary>
    public QueueAttempt? Active()
    {
        using var connection = Connect(true); var body = Scalar(connection, "SELECT body FROM attempts JOIN active ON active.attempt=attempts.identifier") as string; return body is null ? null : Decode<QueueAttempt>(body);
    }

    /// <summary>Reads persisted suspended-launch evidence for real process and job reconciliation.</summary>
    public IReadOnlyList<OwnedProcessEvidence> Processes(string attempt)
    {
        using var connection = Connect(true); using var command = Command(connection, "SELECT body FROM processes WHERE attempt=$attempt ORDER BY sequence", null, ("$attempt", attempt));
        using var reader = command.ExecuteReader(); var result = new List<OwnedProcessEvidence>(); while (reader.Read()) result.Add(Decode<OwnedProcessEvidence>(reader.GetString(0))); return result;
    }

    /// <summary>Returns bounded minimal history; verbose log retention cannot erase unresolved intents.</summary>
    public IReadOnlyList<QueueEvent> History(string? task = null, int limit = 200)
    {
        using var connection = Connect(true); using var command = Command(connection, "SELECT * FROM events WHERE $task IS NULL OR task=$task ORDER BY sequence DESC LIMIT $limit", null, ("$task", task), ("$limit", Math.Clamp(limit, 1, 1000)));
        using var reader = command.ExecuteReader(); var result = new List<QueueEvent>();
        while (reader.Read()) result.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5), reader.GetString(6), reader.GetString(7), reader.GetInt64(8), DateTimeOffset.Parse(reader.GetString(9)))); return result;
    }

    /// <summary>Creates and verifies a consistent backup using SQLite's online backup API, never raw live-file copying.</summary>
    public void Backup(string destination)
    {
        if (File.Exists(destination)) throw new IOException("Backup destination already exists; preserve it.");
        using var source = Connect(true); using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = destination, Pooling = false }.ToString()); target.Open(); source.BackupDatabase(target);
        if ((string?)Scalar(target, "PRAGMA quick_check") != "ok") throw new IOException("Backup integrity check failed; preserve both copies.");
    }

    /// <summary>Restores only into an absent isolated destination and always reinstates startup recovery hold.</summary>
    public static QueueStore RestoreCopy(string backup, string absentDirectory)
    {
        if (Directory.Exists(absentDirectory)) throw new IOException("Restore requires an absent destination; active queue replacement is unavailable.");
        ValidateLocation(absentDirectory); Directory.CreateDirectory(absentDirectory);
        using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString()))
        using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Path.Combine(absentDirectory, "queue.sqlite3"), Pooling = false }.ToString()))
        { source.Open(); target.Open(); source.BackupDatabase(target); }
        var store = new QueueStore(absentDirectory); store.StartupHold(); store.Pause(true); return store;
    }
}
