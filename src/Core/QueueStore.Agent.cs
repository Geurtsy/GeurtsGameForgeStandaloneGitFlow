// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Persists nonsecret adapter settings and attempt-scoped provider decisions in the native queue database.</summary>
public sealed partial class QueueStore
{
    /// <summary>Opens a reviewed continuation draft only for stopped, inspected same-task terminal work; no turn is submitted or approval retained.</summary>
    public QueueTask ContinueImplementation(string identifier, int expectedVersion) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(task => task.Identifier == identifier);
        if (old.RecordVersion != expectedVersion || old.Kind != "implementation" || old.State is not ("AWAITING_REVIEW" or "FAILED" or "CANCELLED") || Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new InvalidOperationException("Continuation requires an inactive reconciled implementation result.");
        var prior = Attempts(identifier).LastOrDefault(attempt => AgentRun(attempt.Identifier) is not null) ?? throw new IOException("No owned attempt to continue.");
        var run = AgentRun(prior.Identifier);
        if (run is null || run.ResultSnapshot.Length == 0 || run.ProviderOutcome is not ("completed" or "failed" or "interrupted") || Processes(prior.Identifier).Any(process => !OwnedChildProcess.IsStopped(process))) throw new IOException("Prior outcome, result or owned process is unresolved; continuation refused.");
        var reviewed = ReviewRecords<ReviewedSource>("sources", identifier).LastOrDefault(value => value.AgentAttempt == prior.Identifier && value.Revision == old.Revision);
        var revised = old with { State = "DRAFT", Stage = "Continuation draft; review retained changes and renew usage consent", Revision = old.Revision + 1, RecordVersion = old.RecordVersion + 1, Approval = null, AgentConsent = null, BaseRevision = reviewed?.Head ?? prior.Snapshot.AgentConsent!.BaseCommit, Validation = "Not run", Integration = "Not run", IntegratedCommit = "", IntegrationDestination = "", IntegrationReference = "", Reason = "", DueAt = null, UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, prior.Identifier, old.State, revised.State, revised.Stage, "Explicit continuation draft; no provider dispatch or replay", "user", 0); return revised;
    });

    /// <summary>Persists the attempt's current stage while retaining the single active slot through human waits.</summary>
    internal void AgentStage(QueueAttempt attempt, string stage) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt); var old = ReadTasks(connection, transaction).Single(task => task.Identifier == attempt.TaskIdentifier);
        var revised = old with { Stage = stage, RecordVersion = old.RecordVersion + 1, UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, old.Identifier, attempt.Identifier, old.State, old.State, stage, "Owned provider lifecycle", attempt.Owner, attempt.Generation); return true;
    });

    /// <summary>Tracks reply delivery and observed native item outcome separately from the already durable human decision.</summary>
    internal void AgentApprovalObservation(QueueAttempt attempt, string identifier, string delivery, string itemOutcome = "Unknown") => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        var row = Scalar(connection, "SELECT body FROM agent_approvals WHERE identifier=$id AND attempt=$attempt", transaction, ("$id", identifier), ("$attempt", attempt.Identifier)) as string ?? throw new IOException("Approval audit identity missing.");
        var old = Decode<AgentApproval>(row); var revised = old with { Delivery = delivery, ItemOutcome = itemOutcome, State = delivery == "SERVER_RESOLVED" && old.State == "PENDING" ? "RESOLVED" : old.State };
        Execute(connection, "UPDATE agent_approvals SET body=$body WHERE identifier=$id", transaction, ("$id", identifier), ("$body", Encode(revised)));
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'REPLY_OBSERVATION',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(revised))); return true;
    });
    /// <summary>Commits unsupported-request denial evidence before any RPC rejection, including nested requests during human waits.</summary>
    internal void RecordAgentSafetyDenial(QueueAttempt attempt, string reason) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'SAFETY_REQUEST_DENIED',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", DiagnosticLog.Redact(reason))); return true;
    });
    /// <summary>Stores bounded public activity after complete-message redaction; raw streamed chunks and private reasoning are excluded.</summary>
    internal void RecordAgentActivity(QueueAttempt attempt, string activity) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        if (Convert.ToInt32(Scalar(connection, "SELECT COUNT(*) FROM agent_events WHERE attempt=$attempt AND kind='PUBLIC_ACTIVITY'", transaction, ("$attempt", attempt.Identifier))) >= 1000) return false;
        var safe = DiagnosticLog.Redact(activity);
        if (safe.Length > 16000) safe = safe[..16000] + " [public activity truncated]";
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'PUBLIC_ACTIVITY',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", safe)); return true;
    });

    /// <summary>Returns only public activity from native task attempts, never private provider history.</summary>
    public IReadOnlyList<string> AgentActivity(string taskIdentifier)
    {
        using var connection = Connect(true); using var command = Command(connection, "SELECT agent_events.body FROM agent_events JOIN attempts ON attempts.identifier=agent_events.attempt WHERE attempts.task=$task AND kind='PUBLIC_ACTIVITY' ORDER BY sequence DESC LIMIT 100", null, ("$task", taskIdentifier));
        using var reader = command.ExecuteReader(); var rows = new List<string>(); while (reader.Read()) rows.Add(reader.GetString(0)); rows.Reverse(); return rows;
    }
    /// <summary>Reads settings without starting Codex, refreshing credentials or selecting a replacement model.</summary>
    public CodexSettings ReadCodexSettings() => Control("codex_settings") is { Length: > 0 } value ? Decode<CodexSettings>(value) : new();

    /// <summary>Saves deliberate model/executable choices only while no attempt owns the queue.</summary>
    public void SaveCodexSettings(CodexSettings settings) => Write((connection, transaction) =>
    {
        if (Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new IOException("Wait for active execution/recovery before changing Codex settings.");
        if (settings.InterruptGraceSeconds is < 2 or > 60 || settings.Executable.Length > 259 || settings.DefaultModel.Length > 200 || settings.DefaultReasoning.Length > 80) throw new InvalidDataException("Invalid bounded Codex settings.");
        SetControl(connection, transaction, "codex_settings", Encode(settings));
        SetControl(connection, transaction, "paused", "true");
        Event(connection, transaction, "", "", "", "SETTINGS", "Codex settings", "Saved explicit choices; execution remains paused and consent must match", "user", 0); return true;
    });

    /// <summary>Binds exact reviewed scope/account/model/policy to an inactive task revision; resume alone supplies no consent.</summary>
    public QueueTask ConsentAgent(string identifier, int expectedVersion, AgentConsent consent) => Write((connection, transaction) =>
    {
        var old = ReadTasks(connection, transaction).Single(value => value.Identifier == identifier);
        if (old.Kind != "implementation" || old.Identifier != consent.TaskIdentifier || old.Repository != consent.Repository || old.RecordVersion != expectedVersion || old.Revision != consent.TaskRevision || old.State is not ("DRAFT" or "QUEUED" or "BLOCKED") || Scalar(connection, "SELECT attempt FROM active", transaction) is not null) throw new InvalidOperationException("Stale task/scope consent; reload inactive work.");
        if (!consent.UsageConsent || consent.Identifier.Length == 0 || consent.AccountReference.Length == 0 || consent.PolicyHash.Length != 64 || consent.InitialSnapshot.Length == 0) throw new InvalidDataException("Explicit account/model usage approval and complete scoped consent are required.");
        var revised = old with { AgentConsent = consent, RecordVersion = old.RecordVersion + 1, Reason = "", UpdatedAt = DateTimeOffset.UtcNow };
        Put(connection, transaction, revised); Event(connection, transaction, identifier, "", old.State, old.State, "Scoped consent", "Account/model/tool/scope frozen; execution still requires admission", "user", 0); return revised;
    });

    /// <summary>Appends a durable provider lifecycle intent before sending each effectful request.</summary>
    public void SaveAgentRun(QueueAttempt attempt, AgentRun run) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        if (run.AttemptIdentifier != attempt.Identifier) throw new InvalidOperationException("Wrong provider attempt identity.");
        Execute(connection, "INSERT INTO agent_runs VALUES($attempt,$body) ON CONFLICT(attempt) DO UPDATE SET body=excluded.body", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(run)));
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,$kind,$body)", transaction, ("$attempt", attempt.Identifier), ("$kind", run.Phase), ("$body", Encode(run)));
        return true;
    });

    /// <summary>Reads only the native attempt's saved provider identity, never searching unrelated provider sessions.</summary>
    public AgentRun? AgentRun(string attemptIdentifier)
    {
        using var connection = Connect(true); var value = Scalar(connection, "SELECT body FROM agent_runs WHERE attempt=$attempt", null, ("$attempt", attemptIdentifier)) as string;
        return value is null ? null : Decode<AgentRun>(value);
    }

    /// <summary>Persists a bounded, nonsecret approval envelope before exposing it to a human or replying to the provider.</summary>
    public void AddAgentApproval(QueueAttempt attempt, AgentApproval approval) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        if (approval.AttemptIdentifier != attempt.Identifier || approval.Summary.Length > 16000 || DiagnosticLog.Redact(approval.Summary) != approval.Summary) throw new InvalidDataException("Unsafe or incorrectly bound approval summary.");
        Execute(connection, "INSERT INTO agent_approvals VALUES($id,$attempt,$body)", transaction, ("$id", approval.Identifier), ("$attempt", attempt.Identifier), ("$body", Encode(approval)));
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'APPROVAL_PENDING',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(approval)));
        return true;
    });

    /// <summary>Lists durable approval metadata; device codes, tokens and private reasoning are never stored here.</summary>
    public IReadOnlyList<AgentApproval> AgentApprovals(string? attemptIdentifier = null)
    {
        using var connection = Connect(true); using var command = Command(connection, "SELECT body FROM agent_approvals" + (attemptIdentifier is null ? "" : " WHERE attempt=$attempt"), null, ("$attempt", attemptIdentifier));
        using var reader = command.ExecuteReader(); var result = new List<AgentApproval>(); while (reader.Read()) result.Add(Decode<AgentApproval>(reader.GetString(0))); return result;
    }

    /// <summary>Persists explicit user answers separately from permission decisions, with exact question identities and no invented defaults.</summary>
    public void AnswerAgentInput(QueueAttempt attempt, string identifier, string connectionIdentifier, string fingerprint, IReadOnlyDictionary<string, string[]> answers) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        var approval = Decode<AgentApproval>((string?)Scalar(connection, "SELECT body FROM agent_approvals WHERE identifier=$id AND attempt=$attempt", transaction, ("$id", identifier), ("$attempt", attempt.Identifier)) ?? throw new InvalidOperationException("Missing input request."));
        var run = Decode<AgentRun>((string?)Scalar(connection, "SELECT body FROM agent_runs WHERE attempt=$attempt", transaction, ("$attempt", attempt.Identifier)) ?? throw new InvalidOperationException("Missing provider identity."));
        if (approval.Method != "item/tool/requestUserInput" || approval.State != "PENDING" || approval.ConnectionIdentifier != connectionIdentifier || run.ConnectionIdentifier != connectionIdentifier || approval.Fingerprint != fingerprint || approval.ThreadIdentifier != run.ThreadIdentifier || approval.TurnIdentifier != run.TurnIdentifier || approval.PolicyHash != attempt.Snapshot.AgentConsent?.PolicyHash || ReadTasks(connection, transaction).Single(task => task.Identifier == attempt.TaskIdentifier).State == "CANCEL_REQUESTED") throw new InvalidOperationException("Stale or mismatched user-input response.");
        var questions = JsonSerializer.Deserialize<JsonElement>(approval.Summary).EnumerateArray().Select(question => question.GetProperty("id").GetString()!).ToArray();
        if (!questions.Order().SequenceEqual(answers.Keys.Order()) || answers.Values.Any(value => value.Length == 0 || value.Length > 20 || value.Any(text => text.Length == 0 || text.Length > 4000 || DiagnosticLog.Redact(text) != text))) throw new InvalidDataException("Answer every supplied question explicitly; do not include credentials.");
        var response = Encode(new { answers = answers.ToDictionary(pair => pair.Key, pair => new { answers = pair.Value }) });
        var revised = approval with { State = "ANSWERED", Decision = response };
        Execute(connection, "UPDATE agent_approvals SET body=$body WHERE identifier=$id", transaction, ("$body", Encode(revised)), ("$id", identifier));
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'USER_INPUT_ANSWERED',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(new { approval.Identifier, QuestionIdentifiers = questions }))); return true;
    });

    /// <summary>Commits a one-use human decision before its RPC response; stale/cancelled/reconnected callbacks cannot grant access.</summary>
    public AgentApproval DecideAgentApproval(QueueAttempt attempt, string identifier, string connectionIdentifier, string fingerprint, string decision) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        var value = Scalar(connection, "SELECT body FROM agent_approvals WHERE identifier=$id AND attempt=$attempt", transaction, ("$id", identifier), ("$attempt", attempt.Identifier)) as string ?? throw new InvalidOperationException("Missing approval.");
        var approval = Decode<AgentApproval>(value);
        var run = Decode<AgentRun>((string?)Scalar(connection, "SELECT body FROM agent_runs WHERE attempt=$attempt", transaction, ("$attempt", attempt.Identifier)) ?? throw new InvalidOperationException("Missing provider identity."));
        if (approval.State != "PENDING" || approval.ConnectionIdentifier != connectionIdentifier || run.ConnectionIdentifier != connectionIdentifier || approval.Fingerprint != fingerprint || approval.ThreadIdentifier != run.ThreadIdentifier || approval.TurnIdentifier != run.TurnIdentifier || approval.PolicyHash != attempt.Snapshot.AgentConsent?.PolicyHash || ReadTasks(connection, transaction).Single(task => task.Identifier == attempt.TaskIdentifier).State == "CANCEL_REQUESTED") throw new InvalidOperationException("Stale, cancelled or mismatched approval refused.");
        if (decision is not ("accept" or "decline" or "cancel") || (decision == "accept" && !approval.CanAccept)) throw new InvalidOperationException("This scope cannot be granted; only a one-use in-scope decision is supported.");
        var revised = approval with { State = "DECIDED", Decision = decision };
        Execute(connection, "UPDATE agent_approvals SET body=$body WHERE identifier=$id", transaction, ("$body", Encode(revised)), ("$id", identifier));
        Execute(connection, "INSERT INTO agent_events(attempt,kind,body) VALUES($attempt,'APPROVAL_DECIDED',$body)", transaction, ("$attempt", attempt.Identifier), ("$body", Encode(revised))); return revised;
    });

    /// <summary>Invalidates approvals from a lost connection; restart never resurrects a prior grant.</summary>
    internal void StaleAgentApprovals(QueueAttempt attempt) => Write((connection, transaction) =>
    {
        Guard(connection, transaction, attempt);
        using var command = Command(connection, "SELECT body FROM agent_approvals WHERE attempt=$attempt", transaction, ("$attempt", attempt.Identifier));
        var rows = new List<AgentApproval>(); using (var reader = command.ExecuteReader()) while (reader.Read()) rows.Add(Decode<AgentApproval>(reader.GetString(0)));
        foreach (var row in rows.Where(value => value.State == "PENDING")) Execute(connection, "UPDATE agent_approvals SET body=$body WHERE identifier=$id", transaction, ("$body", Encode(row with { State = "STALE", Decision = "cancel" })), ("$id", row.Identifier));
        return true;
    });
}
