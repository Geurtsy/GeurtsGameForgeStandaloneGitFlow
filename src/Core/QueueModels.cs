// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Captures a dependency on an exact predecessor revision and its verified task-kind outcome.</summary>
public sealed record QueueDependency(string Predecessor, int Revision, string Outcome = "SUCCEEDED");

/// <summary>Persists editable task data separately from immutable admitted attempts.</summary>
public sealed record QueueTask(string Identifier, string RequestIdentifier, string Kind, string Title,
    string Instructions, string AcceptanceCriteria, RepositoryIdentity Repository, string BaseRevision = "HEAD",
    string Target = "", string State = "DRAFT", string Stage = "Not started", int Priority = 0,
    int Revision = 1, long Sequence = 0, QueueDependency[]? Dependencies = null,
    GitOperationPlan? Approval = null, DateTimeOffset? CreatedAt = null, DateTimeOffset? UpdatedAt = null,
    DateTimeOffset? DueAt = null, string Reason = "", string Validation = "Not run", string Integration = "Not run", int RecordVersion = 1, AgentConsent? AgentConsent = null,
    string ModelOverride = "", string ReasoningOverride = "", string IntegratedCommit = "", string IntegrationDestination = "", string IntegrationReference = "");

/// <summary>Freezes the full reviewed task and execution policy at admission.</summary>
public sealed record QueueAttempt(string Identifier, string TaskIdentifier, int Number, QueueTask Snapshot,
    string Owner, long Generation, string OperationIdentifier, DateTimeOffset StartedAt,
    string Policy = "serial_local_v1; no agents; no integration; no downloads; inspection retry max 3",
    QueueDependency[]? ConsumedDependencies = null, ApplicationPreferences? Preferences = null, string? ResolvedBaseCommit = null, string ExecutionKind = "task");

/// <summary>Append-only outcome evidence retains cancelled, failed and recovered attempts without rewriting them.</summary>
public sealed record QueueEvent(long Sequence, string TaskIdentifier, string AttemptIdentifier, string PreviousState,
    string State, string Stage, string Reason, string Actor, long Generation, DateTimeOffset Time);

/// <summary>Explains dispatch gates without converting workspace preparation into implementation success.</summary>
public sealed record QueueEligibility(QueueTask Task, bool Eligible, string Reason);

/// <summary>Identifies an owned contained process by job, process start time and runner session.</summary>
public sealed record OwnedProcessEvidence(string JobName, int ProcessIdentifier, long ProcessStartTicks, string Executable, int SessionIdentifier = -1);
