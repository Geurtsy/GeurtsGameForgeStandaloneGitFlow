// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Stores non-secret local preferences; provider-managed authentication stays in the dedicated profile.</summary>
public sealed record CodexSettings(string Executable = "", string DefaultModel = "", string DefaultReasoning = "", int InterruptGraceSeconds = 10);

/// <summary>Describes an advertised model capability, never an entitlement or capacity guarantee.</summary>
public sealed record CodexModel(string Identifier, string Name, string[] Reasoning, string DefaultReasoning);

/// <summary>Exposes supported account metadata while keeping tokens and credential files provider-owned.</summary>
public sealed record CodexConnection(string State, string ToolVersion, string AccountReference, string AuthenticationMode,
    string WorkspaceReference, CodexModel[] Models, string SandboxStatus, string Detail, DateTimeOffset ObservedAt, string ExecutableHash, string SchemaHash);

/// <summary>Binds explicit task consent to exact repository, workspace, configuration, account and scope preconditions.</summary>
public sealed record AgentConsent(string Identifier, int TaskRevision, string Workspace, string TaskArea, string[] ProtectedPaths,
    string Model, string Reasoning, string AccountReference, string ExecutableHash, string SchemaHash, string PolicyHash,
    string InitialSnapshot, GitOperationPlan? Preparation, string[] InstructionSources, DateTimeOffset ApprovedAt, bool UsageConsent = false,
    string TaskIdentifier = "", RepositoryIdentity? Repository = null, string BaseCommit = "", string[]? DeniedReadPaths = null,
    string SourceTrust = "", string WorkspaceTrust = "", string? ContinuationThread = null, string? RetainedAttempt = null,
    string ContextDisclosure = "The approved provider receives the task and source it reads within the approved read boundary.", int MaximumTurnSeconds = 180);

/// <summary>Retains one attempt's provider identity, dispatch uncertainty and actual result separately from task success.</summary>
public sealed record AgentRun(string AttemptIdentifier, string ConnectionIdentifier, string? ThreadIdentifier = null,
    string? TurnIdentifier = null, string Phase = "INTENT", string ProviderOutcome = "Unknown", string ResultSnapshot = "", string Detail = "",
    string PreparedSnapshot = "", string PreparedTrust = "", string Usage = "Unknown", string ExtensionsIdentity = "", bool PolicyViolation = false);

/// <summary>Persists a scoped pending request without raw source diffs, reasoning or authentication payloads.</summary>
public sealed record AgentApproval(string Identifier, string AttemptIdentifier, string ConnectionIdentifier, string ThreadIdentifier,
    string TurnIdentifier, string ItemIdentifier, string Method, string RequestIdentifierJson, string Fingerprint,
    string PolicyHash, string Summary, bool CanAccept, string State = "PENDING", string Decision = "",
    string Delivery = "NOT_SENT", string ItemOutcome = "Unknown", string TaskIdentifier = "", string RepositoryRoot = "", string Workspace = "");

/// <summary>Captures observed local bytes and Git metadata independently from an agent's narrative.</summary>
public sealed record AgentChangeSnapshot(string Identity, string Head, string IndexIdentity, string ReferencesIdentity,
    IReadOnlyList<ChangedFile> Changes, IReadOnlyDictionary<string, string> ContentHashes, DateTimeOffset ObservedAt, string Branch = "", RepositoryIdentity? Repository = null,
    IReadOnlyDictionary<string, string>? Metadata = null, string TaskArea = "");

/// <summary>Defines the small implementation boundary consumed by the existing queue, with no alternate scheduler.</summary>
public interface IImplementationExecutor
{
    /// <summary>Explains current admission prerequisites without launching a provider process.</summary>
    string Blocker(QueueTask task);
    /// <summary>Rechecks the immutable task's reviewed prerequisites before durable queue claim.</summary>
    Task PreflightAsync(QueueTask task, CancellationToken cancellationToken);
    /// <summary>Executes at most one admitted scoped turn and persists its inspected outcome.</summary>
    Task ExecuteAsync(QueueAttempt attempt, CancellationToken cancellationToken);
    /// <summary>Reconciles only owned history and actual local evidence, without replaying a turn.</summary>
    Task ReconcileAsync(QueueAttempt attempt, CancellationToken cancellationToken);
    /// <summary>Requests interruption of the exact currently owned attempt.</summary>
    Task InterruptAsync(QueueAttempt attempt);
}
