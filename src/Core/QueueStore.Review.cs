// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;

namespace GeurtsGameForge.GitFlow;

/// <summary>Retains immutable review records and admits explicit continuation stages through the existing task/attempt slot.</summary>
public sealed partial class QueueStore
{
    /// <summary>Appends an integrity-bound snapshot, refusing mismatched task/attempt ownership before persistence.</summary>
    internal void AppendReview<T>(string kind, string identifier, string taskIdentifier, T value, QueueAttempt? attempt = null) => Write((connection, transaction) =>
    {
        if (attempt is not null) Guard(connection, transaction, attempt);
        else if (Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new IOException("Wait for active execution/reconciliation before a review decision.");
        var body = Encode(value);
        if (body.Length > 4 * 1024 * 1024) throw new IOException("Review record exceeds the bounded evidence size.");
        Execute(connection, "INSERT INTO review_records(identifier,kind,task,body,digest) VALUES($id,$kind,$task,$body,$digest)", transaction,
            ("$id", identifier), ("$kind", kind), ("$task", taskIdentifier), ("$body", body), ("$digest", CodexAdapter.Hash(Encoding.UTF8.GetBytes(body))));
        if (kind == "candidates" && value is IntegrationCandidate candidate)
        {
            var task = ReadTasks(connection, transaction).Single(item => item.Identifier == taskIdentifier);
            if (candidate.Plan.Source.TaskIdentifier != taskIdentifier || candidate.Plan.Source.Revision != task.Revision) throw new IOException("Candidate/task revision changed.");
            Put(connection, transaction, task with { Validation = "Not run", Integration = "Not run", IntegratedCommit = "", IntegrationDestination = "", IntegrationReference = "", RecordVersion = task.RecordVersion + 1 });
        }
        Event(connection, transaction, taskIdentifier, attempt?.Identifier ?? "", "", "REVIEW", kind, "Recorded immutable " + kind + " " + identifier, attempt?.Owner ?? "user", attempt?.Generation ?? 0); return true;
    });

    /// <summary>Reads latest logical snapshots in sequence order, detecting edited/missing malformed evidence rather than accepting empty defaults.</summary>
    public IReadOnlyList<T> ReviewRecords<T>(string kind, string? taskIdentifier = null)
    {
        using var connection = Connect(true);
        using var command = Command(connection, "SELECT identifier,body,digest FROM review_records WHERE kind=$kind AND ($task IS NULL OR task=$task) ORDER BY sequence", null, ("$kind", kind), ("$task", taskIdentifier));
        using var reader = command.ExecuteReader(); var rows = new Dictionary<string, T>();
        while (reader.Read())
        {
            var body = reader.GetString(1);
            if (CodexAdapter.Hash(Encoding.UTF8.GetBytes(body)) != reader.GetString(2)) throw new InvalidDataException("Review evidence changed; integration refused.");
            rows[reader.GetString(0)] = Decode<T>(body);
        }
        return rows.Values.ToArray();
    }

    /// <summary>Atomically creates a frozen review-stage attempt after pause and before any external effect.</summary>
    internal QueueAttempt ClaimReview(ReviewOperation operation, string owner, long generation, ApplicationPreferences preferences) => Write((connection, transaction) =>
    {
        if (long.Parse(Control(connection, transaction, "generation")) != generation || Control(connection, transaction, "owner") != owner || Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new IOException("Another attempt or stale owner blocks review execution.");
        if (Control(connection, transaction, "paused") != "true" || Control(connection, transaction, "barrier").Length > 0) throw new IOException("Pause and reconcile before explicit review execution.");
        var task = ReadTasks(connection, transaction).Single(value => value.Identifier == operation.TaskIdentifier);
        if (task.Kind != "implementation" || task.State != "AWAITING_REVIEW") throw new IOException("Select an implementation result awaiting review.");
        var number = Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM attempts WHERE task=$task", transaction, ("$task", task.Identifier))) + 1;
        var attempt = new QueueAttempt(Guid.NewGuid().ToString("N"), task.Identifier, number, task, owner, generation, operation.Identifier, DateTimeOffset.UtcNow,
            Policy: "explicit revision-bound review stage; no agent execution; no automatic integration/retry", Preferences: preferences, ExecutionKind: "review");
        Execute(connection, "INSERT INTO attempts VALUES($id,$task,$number,$body)", transaction, ("$id", attempt.Identifier), ("$task", task.Identifier), ("$number", number), ("$body", Encode(attempt)));
        Execute(connection, "INSERT INTO operations VALUES($id,$attempt,$intent)", transaction, ("$id", operation.Identifier), ("$attempt", attempt.Identifier), ("$intent", "Reviewed " + operation.Action + "; exact subject " + operation.Subject));
        Execute(connection, "INSERT INTO active VALUES(1,$attempt,$owner,$generation)", transaction, ("$attempt", attempt.Identifier), ("$owner", owner), ("$generation", generation));
        var revised = task with { State = "RUNNING", Stage = operation.Action, RecordVersion = task.RecordVersion + 1, UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, task.Identifier, attempt.Identifier, task.State, revised.State, revised.Stage, "Explicit one-stage review admission", owner, generation); return attempt;
    });

    /// <summary>Updates validation/integration projections while their immutable evidence remains separate and task revision stays frozen.</summary>
    internal void ReviewProjection(QueueAttempt attempt, string? validation = null, string? integration = null, string? commit = null, IntegrationDestination? destination = null) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt); var old = ReadTasks(connection, transaction).Single(task => task.Identifier == attempt.TaskIdentifier);
        Put(connection, transaction, old with { Validation = validation ?? old.Validation, Integration = integration ?? old.Integration,
            IntegratedCommit = commit ?? old.IntegratedCommit, IntegrationDestination = destination?.Root ?? old.IntegrationDestination,
            IntegrationReference = destination?.Reference ?? old.IntegrationReference, RecordVersion = old.RecordVersion + 1 }); return true;
    });
}
