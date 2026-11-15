// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

public sealed partial class CodexExecutor
{
    /// <summary>Multiplexes stream events and multiple human waits without blocking the RPC reader or replaying decisions.</summary>
    private async Task<string> ReadTurnAsync(QueueAttempt attempt, AppServerTransport transport, AgentRun run, CancellationToken cancellationToken)
    {
        var items = new Dictionary<string, JsonElement>();
        var pending = new Dictionary<string, (AgentApproval Approval, JsonElement Identifier)>();
        var publicOutput = new Dictionary<string, StringBuilder>();
        Task<bool>? eventReady = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (transport.Failure.Length > 0) throw new AppServerException(transport.Failure);
            foreach (var key in pending.Keys.ToArray())
            {
                var request = pending[key]; var decision = store.AgentApprovals(attempt.Identifier).Single(value => value.Identifier == request.Approval.Identifier);
                if (decision.State == "PENDING") continue;
                if (decision.State is not ("DECIDED" or "ANSWERED")) throw new AgentPolicyException("Pending request became stale; no reply replayed.");
                if (decision.Method == "item/tool/requestUserInput" && decision.State != "ANSWERED") throw new OperationCanceledException("Human cancelled the question; no answer was invented.");
                store.AgentApprovalObservation(attempt, decision.Identifier, "SEND_INTENT");
                if (decision.State == "ANSWERED") await transport.ReplyAsync(request.Identifier, JsonSerializer.Deserialize<JsonElement>(decision.Decision), cancellationToken);
                else await transport.ReplyAsync(request.Identifier, new { decision = decision.Decision }, cancellationToken);
                store.AgentApprovalObservation(attempt, decision.Identifier, "SENT_UNACKNOWLEDGED");
                pending.Remove(key); Changed?.Invoke();
            }
            if (pending.Count == 0) storeStageIfNeeded("Executing one authorized turn");
            eventReady ??= transport.Events.WaitToReadAsync(cancellationToken).AsTask();
            if (pending.Count > 0 && await Task.WhenAny(eventReady, Task.Delay(100, cancellationToken)) != eventReady) continue;
            if (!await eventReady) throw new AppServerException("Provider disconnected without a terminal observation.");
            eventReady = null;
            while (transport.Events.TryRead(out var message))
            {
                var method = CodexAdapter.Text(message, "method") ?? throw new AppServerException("Event lacks method identity.");
                if (!message.TryGetProperty("params", out var parameters)) throw new AppServerException("Event lacks parameters.");
                var thread = CodexAdapter.Text(parameters, "threadId"); var turn = CodexAdapter.Text(parameters, "turnId");
                if (message.TryGetProperty("id", out var identifier))
                {
                    var itemIdentifier = CodexAdapter.Text(parameters, "itemId") ?? "";
                    var known = method is "item/fileChange/requestApproval" or "item/commandExecution/requestApproval" or "item/tool/requestUserInput";
                    var belongs = thread == run.ThreadIdentifier && turn == run.TurnIdentifier && itemIdentifier.Length > 0;
                    var summary = method == "item/tool/requestUserInput" && parameters.TryGetProperty("questions", out var questions) ? questions.GetRawText() : method + "\nReason: " + (CodexAdapter.Text(parameters, "reason") ?? "Not supplied") + "\nCommand: " + (CodexAdapter.Text(parameters, "command") ?? "Not supplied");
                    var canAccept = known && belongs && method == "item/fileChange/requestApproval" && (!parameters.TryGetProperty("grantRoot", out var root) || root.ValueKind == JsonValueKind.Null)
                        && items.TryGetValue(itemIdentifier, out var fileItem) && InScopeFileItem(attempt.Snapshot.AgentConsent!, fileItem);
                    if (items.TryGetValue(itemIdentifier, out var item) && item.TryGetProperty("changes", out var changes)) summary += "\nPaths: " + string.Join("; ", changes.EnumerateArray().Select(change => CodexAdapter.Text(change, "path")));
                    if (method != "item/tool/requestUserInput") summary += "\nDecision scope: this request once; sandbox escape, network and protected writes cannot be granted.";
                    var sanitized = DiagnosticLog.Redact(summary);
                    if (sanitized.Length > 16000) throw new AgentPolicyException("Human request exceeded the supported display boundary.");
                    var fingerprint = CodexAdapter.Hash(Encoding.UTF8.GetBytes(transport.ConnectionIdentifier + "|" + method + "|" + identifier.GetRawText() + "|" + DiagnosticLog.Redact(parameters.GetRawText())));
                    var approval = new AgentApproval(Guid.NewGuid().ToString("N"), attempt.Identifier, transport.ConnectionIdentifier, thread ?? "", turn ?? "", itemIdentifier, method, identifier.GetRawText(), fingerprint, attempt.Snapshot.AgentConsent!.PolicyHash, sanitized, canAccept,
                        TaskIdentifier: attempt.TaskIdentifier, RepositoryRoot: attempt.Snapshot.Repository.Root, Workspace: attempt.Snapshot.AgentConsent.Workspace);
                    store.AddAgentApproval(attempt, approval); Changed?.Invoke();
                    if (!known || !belongs || method != "item/tool/requestUserInput" && !canAccept)
                    {
                        store.RecordAgentSafetyDenial(attempt, "Denied request " + approval.Identifier + " before RPC response; no scope expansion");
                        if (known && belongs && method != "item/tool/requestUserInput")
                        {
                            store.DecideAgentApproval(attempt, approval.Identifier, transport.ConnectionIdentifier, approval.Fingerprint, "decline");
                            store.AgentApprovalObservation(attempt, approval.Identifier, "SEND_INTENT");
                            await transport.ReplyAsync(identifier, new { decision = "decline" }, cancellationToken);
                            store.AgentApprovalObservation(attempt, approval.Identifier, "SENT_UNACKNOWLEDGED");
                        }
                        else await transport.RejectAsync(identifier, cancellationToken);
                        throw new AgentPolicyException("Unknown, unbound or out-of-scope permission request denied.");
                    }
                    if (pending.Count >= 32 || pending.ContainsKey(identifier.GetRawText())) throw new AgentPolicyException("Duplicate request identity or excessive pending requests.");
                    pending.Add(identifier.GetRawText(), (approval, identifier.Clone()));
                    storeStageIfNeeded(method == "item/tool/requestUserInput" ? "Waiting for explicit user input" : "Waiting for tool approval");
                    continue;
                }
                if (thread is not null && thread != run.ThreadIdentifier || turn is not null && turn != run.TurnIdentifier) throw new AgentPolicyException("Foreign thread/turn event refused.");
                if (method == "thread/started" && parameters.TryGetProperty("thread", out var started) && CodexAdapter.Text(started, "id") != run.ThreadIdentifier) throw new AgentPolicyException("Unexpected child conversation; subagents are disabled.");
                if (method is "item/agentMessage/delta" or "item/commandExecution/outputDelta")
                {
                    var itemIdentifier = CodexAdapter.Text(parameters, "itemId") ?? "";
                    if (itemIdentifier.Length == 0) throw new AppServerException("Public delta lacks item identity.");
                    if (!publicOutput.TryGetValue(itemIdentifier, out var buffer))
                    {
                        if (publicOutput.Count >= 32) continue; // Cosmetic text only. Lifecycle/decision events are never dropped.
                        publicOutput[itemIdentifier] = buffer = new StringBuilder();
                    }
                    var delta = CodexAdapter.Text(parameters, "delta") ?? "";
                    if (buffer.Length < 65536) buffer.Append(delta.AsSpan(0, Math.Min(delta.Length, 65536 - buffer.Length)));
                }
                else if (method is "item/started" or "item/completed")
                {
                    var item = parameters.GetProperty("item"); var id = item.GetProperty("id").GetString()!; var type = CodexAdapter.Text(item, "type") ?? "unknown";
                    if (type is "mcpToolCall" or "dynamicToolCall" or "webSearch" or "imageGeneration" or "collabAgentToolCall") throw new AgentPolicyException("Unapproved executable tool item: " + type);
                    if (type == "fileChange") { if (items.Count >= 2048 && !items.ContainsKey(id)) throw new AppServerException("Item count exceeded the supported bound."); items[id] = item.Clone(); }
                    if (method == "item/completed")
                    {
                        publicOutput.Remove(id, out var buffered);
                        if (type == "agentMessage") store.RecordAgentActivity(attempt, "Agent: " + (CodexAdapter.Text(item, "text") ?? buffered?.ToString() ?? "[No public text]"));
                        else if (type == "commandExecution") store.RecordAgentActivity(attempt, "Command: " + (CodexAdapter.Text(item, "command") ?? "Unknown") + "\nDirectory: " + (CodexAdapter.Text(item, "cwd") ?? "Unknown") + "\nExit: " + (item.TryGetProperty("exitCode", out var exit) ? exit.GetRawText() : "Unknown") + "\nOutput:\n" + (CodexAdapter.Text(item, "aggregatedOutput") ?? buffered?.ToString() ?? "[No public output]"));
                        foreach (var approval in store.AgentApprovals(attempt.Identifier).Where(value => value.ConnectionIdentifier == transport.ConnectionIdentifier && value.ItemIdentifier == id && value.Delivery != "NOT_SENT")) store.AgentApprovalObservation(attempt, approval.Identifier, approval.Delivery, CodexAdapter.Text(item, "status") ?? "Item completed");
                    }
                    if (type is "commandExecution" or "fileChange") store.RecordAgentActivity(attempt, method + " · " + type + " · " + id);
                    Changed?.Invoke();
                }
                else if (method == "error")
                {
                    var error = parameters.GetProperty("error");
                    var detail = DiagnosticLog.Redact("Provider reported: " + (CodexAdapter.Text(error, "message") ?? "Unspecified provider failure"));
                    if (detail.Length > 1600) detail = detail[..1600];
                    store.RecordAgentActivity(attempt, detail);
                    Save(attempt, _run! with { Detail = detail });
                    // An error event is not terminal evidence; preserve the exact eventual failed/interrupted/unknown outcome.
                }
                else if (method == "thread/tokenUsage/updated")
                {
                    var usage = parameters.GetProperty("tokenUsage"); var total = usage.GetProperty("total");
                    var measured = new Dictionary<string, long>();
                    foreach (var field in new[] { "inputTokens", "cachedInputTokens", "outputTokens", "reasoningOutputTokens", "totalTokens" }) if (total.TryGetProperty(field, out var value) && value.TryGetInt64(out var number)) measured[field] = number;
                    Save(attempt, _run! with { Usage = JsonSerializer.Serialize(measured) });
                }
                else if (method == "serverRequest/resolved")
                {
                    if (parameters.TryGetProperty("requestId", out var requestId))
                    {
                    pending.Remove(requestId.GetRawText());
                    foreach (var approval in store.AgentApprovals(attempt.Identifier).Where(value => value.ConnectionIdentifier == transport.ConnectionIdentifier && value.RequestIdentifierJson == requestId.GetRawText())) store.AgentApprovalObservation(attempt, approval.Identifier, "SERVER_RESOLVED", approval.ItemOutcome);
                    }
                }
                else if (method == "turn/completed")
                {
                    var completed = parameters.GetProperty("turn");
                    if (CodexAdapter.Text(completed, "id") != run.TurnIdentifier || CodexAdapter.Text(completed, "status") is not ("completed" or "failed" or "interrupted")) throw new AgentPolicyException("Terminal identity/status is unknown.");
                    return completed.GetProperty("status").GetString()!;
                }
                else if (method.Contains("approval", StringComparison.OrdinalIgnoreCase) || method.Contains("permission", StringComparison.OrdinalIgnoreCase) || method.Contains("elicitation", StringComparison.OrdinalIgnoreCase) || method == "account/updated") throw new AgentPolicyException("Safety/account state changed; interrupt and renew consent.");
                else if (method is not ("thread/started" or "thread/status/changed" or "thread/name/updated" or "turn/started" or "turn/diff/updated" or "turn/plan/updated" or "item/fileChange/outputDelta" or "item/commandExecution/terminalInteraction")) throw new AgentPolicyException("Unsupported event under the pinned contract: " + method);
            }
        }

        /// <summary>Publishes a stage only when it changes, avoiding repetitive durable writes on metadata polls.</summary>
        void storeStageIfNeeded(string stage) { if (store.Task(attempt.TaskIdentifier).Stage != stage) { store.AgentStage(attempt, stage); Changed?.Invoke(); } }
    }
}

/// <summary>Distinguishes policy denial from a known pre-send operational failure or a user cancellation.</summary>
internal sealed class AgentPolicyException(string message) : IOException(message);
