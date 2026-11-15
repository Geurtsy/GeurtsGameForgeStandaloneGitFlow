// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Runs a single scoped implementation turn under the existing queue owner, job containment and global mutation gate.</summary>
public sealed partial class CodexExecutor(QueueStore store, CodexAdapter adapter, AgentScope scope, OperationJournal journal) : IImplementationExecutor
{
    internal static Action<string>? TestBoundary;
    private AppServerTransport? _active;
    private AgentRun? _run;
    public event Action? Changed;

    /// <summary>Returns an actual prerequisite blocker without starting an App Server or refreshing authentication.</summary>
    public string Blocker(QueueTask task)
    {
        var blocker = adapter.ExecutionBlocker(scope.EffectiveSettings(task), task.AgentConsent);
        if (blocker.Length != 0) return blocker;
        return task.AgentConsent is null ? "Review and approve exact task scope first" : task.AgentConsent.TaskRevision != task.Revision ? "Task revision changed; renew consent" : "";
    }

    /// <summary>Rechecks actual workspace bytes and consent before queue claim; no workspace or provider turn is created.</summary>
    public async Task PreflightAsync(QueueTask task, CancellationToken cancellationToken)
    {
        var blocker = Blocker(task); if (blocker.Length > 0) throw new IOException(blocker);
        using var gate = journal.Acquire(task.Repository);
        await scope.CheckConsentAsync(task, cancellationToken);
    }

    /// <summary>Commits send intent, dispatches once, persists approvals and inspects actual resulting changes after all owned processes stop.</summary>
    public async Task ExecuteAsync(QueueAttempt attempt, CancellationToken cancellationToken)
    {
        var consent = attempt.Snapshot.AgentConsent ?? throw new IOException("Missing frozen agent consent.");
        using var turnDeadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        using var gate = journal.AcquireLease(attempt.Snapshot.Repository);
        await scope.CheckConsentAsync(attempt.Snapshot, cancellationToken);
        using var profile = await adapter.OwnProfileAsync(cancellationToken);
        var settings = scope.EffectiveSettings(attempt.Snapshot);
        var currentBlocker = adapter.ExecutionBlocker(settings, consent);
        if (currentBlocker.Length > 0) throw new IOException(currentBlocker);
        AgentRun? preparedRun = null;
        if (consent.Preparation is not null)
        {
            // Verify identity before any preparatory write; the same global lease spans preparation and the model turn.
            await using var admission = await adapter.OpenAsync(settings, cancellationToken);
            var admissionAccount = CodexAdapter.AccountIdentity(await admission.RequestAsync("account/read", new { refreshToken = false }, cancellationToken));
            if (admissionAccount.Reference != consent.AccountReference) throw new IOException("Account changed; preparation was not dispatched.");
            preparedRun = new(attempt.Identifier, admission.ConnectionIdentifier, Phase: "PREPARATION_INTENT", ProviderOutcome: "notStarted");
            store.SaveAgentRun(attempt, preparedRun); store.AgentStage(attempt, "Preparing approved workspace");
            await scope.ReserveAsync(attempt);
            var prepared = await scope.PrepareAsync(attempt, gate, cancellationToken);
            preparedRun = preparedRun with { Phase = "WORKSPACE_PREPARED", PreparedSnapshot = JsonSerializer.Serialize(prepared.Snapshot), PreparedTrust = prepared.Trust };
            store.SaveAgentRun(attempt, preparedRun);
        }
        await using var transport = await adapter.OpenAsync(settings, cancellationToken, consent);
        _active = transport;
        var run = (preparedRun ?? new AgentRun(attempt.Identifier, transport.ConnectionIdentifier, ProviderOutcome: "notStarted")) with { ConnectionIdentifier = transport.ConnectionIdentifier };
        _run = run;
        try
        {
            store.SaveAgentRun(attempt, run);
            await scope.ReserveAsync(attempt);
            store.AgentStage(attempt, "Connecting scoped Codex thread");
            var account = CodexAdapter.AccountIdentity(await transport.RequestAsync("account/read", new { refreshToken = false }, cancellationToken));
            if (account.Reference != consent.AccountReference) throw new IOException("Provider account changed after review; turn refused.");
            run = run with { ExtensionsIdentity = await adapter.AuditExtensionsAsync(transport, consent.Workspace, cancellationToken) }; Save(attempt, run);
            run = run with { Phase = "THREAD_SEND_INTENT" }; Save(attempt, run);
            var thread = await adapter.StartOwnedThreadAsync(transport, consent, cancellationToken);
            var threadIdentifier = thread.GetProperty("thread").GetProperty("id").GetString()!;
            run = run with { ThreadIdentifier = threadIdentifier, Phase = "THREAD_CREATED" }; Save(attempt, run);
            if (CodexAdapter.Text(thread, "model") != consent.Model || CodexAdapter.Text(thread, "modelProvider") != "openai" || CodexAdapter.Text(thread, "approvalsReviewer") != "user" || CodexAdapter.Text(thread, "approvalPolicy") != "on-request" || !string.Equals(Path.GetFullPath(thread.GetProperty("cwd").GetString()!), Path.GetFullPath(consent.Workspace), StringComparison.OrdinalIgnoreCase)
                || !thread.TryGetProperty("activePermissionProfile", out var effective) || CodexAdapter.Text(effective, "id") != "gitflow-task"
                || !thread.GetProperty("runtimeWorkspaceRoots").EnumerateArray().Select(value => value.GetString()).SequenceEqual(new[] { consent.Workspace })) throw new IOException("Effective provider model, reviewer, directory or permission profile differs from consent.");
            // The response can be lost after dispatch. This intent is never converted into an automatic resend.
            run = run with { Phase = "TURN_SEND_INTENT" }; Save(attempt, run);
            turnDeadline.CancelAfter(TimeSpan.FromSeconds(consent.MaximumTurnSeconds));
            var turn = await transport.RequestAsync("turn/start", new { threadId = threadIdentifier, model = consent.Model, effort = consent.Reasoning, input = new[] { new { type = "text", text = "Task: " + attempt.Snapshot.Title + "\nInstructions:\n" + attempt.Snapshot.Instructions + "\nAcceptance criteria:\n" + attempt.Snapshot.AcceptanceCriteria + "\nApproved task area: " + consent.TaskArea } } }, turnDeadline.Token);
            TestBoundary?.Invoke("turn_reply_before_identity_commit");
            run = run with { TurnIdentifier = turn.GetProperty("turn").GetProperty("id").GetString(), Phase = "TURN_RUNNING" }; Save(attempt, run);
            store.AgentStage(attempt, "Executing one authorized turn");
            var terminal = await ReadTurnAsync(attempt, transport, run, turnDeadline.Token);
            run = _run! with { Phase = "PROVIDER_TERMINAL", ProviderOutcome = terminal }; Save(attempt, run);
            await transport.StopAsync();
            await InspectAndFinishAsync(attempt, run, terminal == "interrupted", false);
        }
        catch (Exception exception)
        {
            // An acknowledged interrupt is not proof of termination. The owned job is closed/proved empty before inspection.
            try { await InterruptAsync(attempt); }
            finally { await transport.StopAsync(); }
            run = _run ?? run;
            store.StaleAgentApprovals(attempt);
            if (run.TurnIdentifier is null && run.Phase == "TURN_SEND_INTENT")
            {
                store.Finish(attempt, "BLOCKED", "Turn dispatch may have occurred but its identity is unknown; no replay", "Inspect the owned task worktree and provider history explicitly");
                return;
            }
            var failure = turnDeadline.IsCancellationRequested && !cancellationToken.IsCancellationRequested ? "Approved turn time limit reached; interrupted and inspected without retry" : DiagnosticLog.Redact(exception.Message);
            var definitelyNotSent = run.TurnIdentifier is null && run.Phase is not ("TURN_SEND_INTENT" or "INTERRUPT_INTENT");
            var observedOutcome = run.ProviderOutcome is "completed" or "failed" or "interrupted" ? run.ProviderOutcome : "unknown";
            run = run with { Detail = failure[..Math.Min(1600, failure.Length)], Phase = "CONNECTION_ENDED", ProviderOutcome = definitelyNotSent ? "notStarted" : observedOutcome, PolicyViolation = exception is AgentPolicyException }; Save(attempt, run);
            await InspectAndFinishAsync(attempt, run, cancellationToken.IsCancellationRequested && run.ProviderOutcome != "completed" || run.ProviderOutcome == "interrupted", false);
        }
        finally { _active = null; _run = null; if (store.Active()?.Identifier == attempt.Identifier) store.StaleAgentApprovals(attempt); Changed?.Invoke(); }
    }

    /// <summary>Grants only individually identified file paths contained within the previously reviewed write area.</summary>
    internal static bool InScopeFileItem(AgentConsent consent, JsonElement item)
    {
        if (!item.TryGetProperty("changes", out var changes) || changes.GetArrayLength() == 0) return false;
        foreach (var change in changes.EnumerateArray())
        {
            var path = Path.GetFullPath(change.GetProperty("path").GetString()!, consent.Workspace);
            if (!AgentScope.Contains(consent.TaskArea, path) || consent.ProtectedPaths.Any(value => AgentScope.Contains(value, path))) return false;
            RepositoryOperations.RejectLinks(path);
            if (!change.TryGetProperty("kind", out var kind) || CodexAdapter.Text(kind, "type") is not ("add" or "delete" or "update")) return false;
            if (kind.TryGetProperty("move_path", out var moved) && moved.ValueKind == JsonValueKind.String)
            {
                var destination = Path.GetFullPath(moved.GetString()!, consent.Workspace);
                if (!AgentScope.Contains(consent.TaskArea, destination) || consent.ProtectedPaths.Any(value => AgentScope.Contains(value, destination))) return false;
                RepositoryOperations.RejectLinks(destination);
            }
        }
        return true;
    }

    /// <summary>Requests interrupt for the exact owned turn; closing the job later provides the independent process-stop proof.</summary>
    public async Task InterruptAsync(QueueAttempt attempt)
    {
        if (_active is { } transport && _run is { TurnIdentifier: not null } run && run.AttemptIdentifier == attempt.Identifier)
        {
            if (run.ProviderOutcome is "completed" or "failed" or "interrupted") return;
            Save(attempt, run with { Phase = "INTERRUPT_INTENT" });
            using var grace = new CancellationTokenSource(TimeSpan.FromSeconds(store.ReadCodexSettings().InterruptGraceSeconds));
            try
            {
                await transport.RequestAsync("turn/interrupt", new { threadId = run.ThreadIdentifier, turnId = run.TurnIdentifier }, grace.Token);
                await foreach (var message in transport.Events.ReadAllAsync(grace.Token))
                {
                    if (message.TryGetProperty("id", out var request)) { store.RecordAgentSafetyDenial(attempt, "Request denied during interruption"); await transport.RejectAsync(request, grace.Token); continue; }
                    if (CodexAdapter.Text(message, "method") != "turn/completed") continue;
                    var parameters = message.GetProperty("params"); var terminal = parameters.GetProperty("turn");
                    if (CodexAdapter.Text(parameters, "threadId") != run.ThreadIdentifier || CodexAdapter.Text(terminal, "id") != run.TurnIdentifier || CodexAdapter.Text(terminal, "status") is not ("completed" or "failed" or "interrupted")) throw new AgentPolicyException("Mismatched terminal observation during interruption.");
                    Save(attempt, _run! with { Phase = "INTERRUPT_TERMINAL_OBSERVED", ProviderOutcome = terminal.GetProperty("status").GetString()! }); return;
                }
            }
            catch (Exception exception) when (exception is IOException or TimeoutException or OperationCanceledException) { }
        }
    }

    /// <summary>Reads only an owned thread after proving old jobs stopped; never replays a turn or restores an old approval.</summary>
    public async Task ReconcileAsync(QueueAttempt attempt, CancellationToken cancellationToken)
    {
        using var gate = journal.AcquireLease(attempt.Snapshot.Repository);
        if (store.Processes(attempt.Identifier).Any(process => !OwnedChildProcess.IsStopped(process))) throw new IOException("Owned provider job may still exist; recovery stays blocked.");
        store.StaleAgentApprovals(attempt);
        var run = store.AgentRun(attempt.Identifier);
        if (run is null) { store.Finish(attempt, "FAILED", "No provider dispatch intent was persisted; renew consent before retry", "Owned jobs stopped", true); return; }
        if (run.TurnIdentifier is null && run.Phase != "TURN_SEND_INTENT")
        {
            if (attempt.Snapshot.AgentConsent!.Preparation is not null) run = await scope.RecoverPreparationAsync(attempt, run, gate, cancellationToken);
            if (run.PreparedSnapshot.Length == 0 && !Directory.Exists(attempt.Snapshot.AgentConsent.Workspace)) { store.Finish(attempt, "FAILED", "No model turn was sent; preparation has no retained workspace", "No replay", true); return; }
            run = run with { ProviderOutcome = "notStarted" }; Save(attempt, run);
        }
        if (run.TurnIdentifier is null && run.Phase == "TURN_SEND_INTENT") { store.Finish(attempt, "BLOCKED", "Turn may have been sent; identity unavailable. No replay or unrelated session search", "Manual inspection required", true); return; }
        if (run.TurnIdentifier is not null && run.ProviderOutcome is not ("completed" or "failed" or "interrupted"))
        {
            using var profile = await adapter.OwnProfileAsync(cancellationToken);
            await using var transport = await adapter.OpenAsync(store.ReadCodexSettings(), cancellationToken);
            var identity = CodexAdapter.AccountIdentity(await transport.RequestAsync("account/read", new { refreshToken = false }, cancellationToken));
            if (identity.Reference != attempt.Snapshot.AgentConsent!.AccountReference) throw new IOException("Recovery account differs; no provider history inspected.");
            var response = await transport.RequestAsync("thread/read", new { threadId = run.ThreadIdentifier, includeTurns = true }, cancellationToken);
            if (CodexAdapter.Text(response.GetProperty("thread"), "id") != run.ThreadIdentifier) throw new IOException("Provider returned a different history identity; no recovery inference made.");
            var matching = response.GetProperty("thread").GetProperty("turns").EnumerateArray().Where(turn => CodexAdapter.Text(turn, "id") == run.TurnIdentifier).ToArray();
            if (matching.Length != 1 || CodexAdapter.Text(matching[0], "status") is not ("completed" or "interrupted" or "failed")) throw new IOException("Owned turn outcome remains unknown; no replay.");
            run = run with { ProviderOutcome = matching[0].GetProperty("status").GetString()!, Phase = "RECOVERED_TERMINAL" }; Save(attempt, run);
        }
        await InspectAndFinishAsync(attempt, run, store.Task(attempt.TaskIdentifier).State == "CANCEL_REQUESTED" || run.ProviderOutcome == "interrupted", true);
    }

    /// <summary>Requires real file/index/ref observations; provider success alone cannot satisfy implementation dependencies.</summary>
    private async Task InspectAndFinishAsync(QueueAttempt attempt, AgentRun run, bool cancelled, bool recovery)
    {
        if (store.Processes(attempt.Identifier).Any(process => !OwnedChildProcess.IsStopped(process))) throw new IOException("Owned execution has not been proved stopped; result publication refused.");
        var consent = attempt.Snapshot.AgentConsent!;
        var before = JsonSerializer.Deserialize<AgentChangeSnapshot>(run.PreparedSnapshot.Length > 0 ? run.PreparedSnapshot : consent.InitialSnapshot)!;
        if (run.PreparedTrust.Length > 0) consent = consent with { WorkspaceTrust = run.PreparedTrust };
        store.AgentStage(attempt, "Reconciling actual changes; validation and integration not run");
        var after = await scope.SnapshotAsync(consent.Workspace, taskArea: consent.TaskArea, protectedPaths: consent.ProtectedPaths);
        var violation = AgentScope.Violation(consent, before, after);
        var configurationViolation = await scope.ConfigurationViolationAsync(consent);
        if (violation.Length == 0) violation = configurationViolation;
        run = run with { Phase = "ACTUAL_CHANGES_INSPECTED", ResultSnapshot = JsonSerializer.Serialize(after), Detail = violation.Length > 0 ? violation : run.Detail }; Save(attempt, run);
        store.StaleAgentApprovals(attempt);
        var outcome = violation.Length > 0 || run.ProviderOutcome == "unknown" || run.PolicyViolation ? "BLOCKED" : cancelled ? "CANCELLED" : run.ProviderOutcome == "completed" ? "AWAITING_REVIEW" : "FAILED";
        store.Finish(attempt, outcome, violation.Length > 0 ? violation : "Provider " + run.ProviderOutcome + "; actual changes inspected. " + run.Detail + " Validation and integration: Not run", run.ResultSnapshot, recovery);
    }

    /// <summary>Persists lifecycle state before exposing the new local identity to callbacks.</summary>
    private void Save(QueueAttempt attempt, AgentRun run) { store.SaveAgentRun(attempt, run); _run = run; Changed?.Invoke(); }
}
