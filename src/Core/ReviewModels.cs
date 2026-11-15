// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Binds a deliberately selected existing task commit to actual M4 result and current retained workspace content.</summary>
public sealed record ReviewedSource(string Identifier, string TaskIdentifier, int Revision, string AgentAttempt, string AgentResult,
    RepositoryIdentity Repository, string Workspace, string Snapshot, string Head, string Tree, string Trust, string Review, DateTimeOffset CreatedAt,
    string Actor = "", DateTimeOffset? SelectedAt = null);

/// <summary>Records an exact local bare destination; other destination types retain honest capability blockers.</summary>
public sealed record IntegrationDestination(string Kind, string Root, string CommonDirectory, string Reference, string Target, string Trust, string Ownership);

/// <summary>Freezes the preparation side effects without creating a workspace, target commit or approval.</summary>
public sealed record CandidatePlan(string Identifier, ReviewedSource Source, IntegrationDestination Destination, string Strategy,
    string Workspace, string Branch, GitOperationPlan WorktreePlan, string Summary, DateTimeOffset CreatedAt);

/// <summary>Preserves exact candidate parents/tree and conflicts separately from validation and integration outcomes.</summary>
public sealed record IntegrationCandidate(string Identifier, CandidatePlan Plan, string State, string Commit = "", string Tree = "",
    string Snapshot = "", string Trust = "", string Detail = "", string Attempt = "");

/// <summary>Defines an explicitly versioned validation policy; repository task text cannot grant commands or alter requirements.</summary>
public sealed record ValidationProfile(string Identifier, string Version, string Kind, string Executable, string[] Arguments,
    string WorkingDirectory, string[] WriteDirectories, string[] ReadDirectories, string Parser, int TimeoutSeconds,
    bool Required, bool RequireTests, string[] ManualRequirements, string ExecutableIdentity = "", bool Network = false, string EnvironmentPolicy = "minimal_windows_run_home_v2", string WrapperIdentity = "");

/// <summary>Captures candidate/profile/executable/scope consent before any validator launch.</summary>
public sealed record ValidationConsent(string Identifier, string Candidate, string Commit, string Tree, ValidationProfile Profile,
    string Policy, string Actor, DateTimeOffset ApprovedAt);

/// <summary>Stores actual fresh report counts and immutable evidence, independently of narrative or human review.</summary>
public sealed record ValidationEvidence(string Identifier, string Candidate, string Consent, string State, string Commit, string Tree,
    string Policy, string Directory, string Report, string ReportIdentity, int Passed, int Failed, int Skipped,
    string Detail, DateTimeOffset StartedAt, DateTimeOffset? EndedAt = null, string Attempt = "", string ToolVersion = "");

/// <summary>Captures deliberate manual acceptance with its declared requirement and immutable candidate/policy identities.</summary>
public sealed record ManualAcceptance(string Identifier, string Candidate, string Policy, string Requirement, string Evidence, string Actor, DateTimeOffset Time);

/// <summary>Freezes R/H/T/C/P/V, destination, actor and exact action; it is neither publication consent nor agent consent.</summary>
public sealed record IntegrationApproval(string Identifier, string Candidate, string Source, int Revision, string Head,
    IntegrationDestination Destination, string Commit, string Tree, string Validation, string Policy,
    string[] ManualEvidence, string Actor, DateTimeOffset Time, string Action = "integrate");

/// <summary>Separates local object transfer consent from the final target update decision.</summary>
public sealed record PublicationConsent(string Identifier, string Candidate, string Commit, IntegrationDestination Destination,
    string Actor, DateTimeOffset Time, string Scope = "local_bare_objects_only");

/// <summary>Persists durable logical-operation state; an uncertain send is never automatically replayed.</summary>
public sealed record ReviewOperation(string Identifier, string TaskIdentifier, string Action, string Subject, string State,
    string Attempt = "", string Detail = "", string Before = "", string After = "", DateTimeOffset? UpdatedAt = null, string Actor = "");

/// <summary>Retains a human decline/request-changes event without resuming an agent or rewriting earlier approval history.</summary>
public sealed record ReviewDecision(string Identifier, string Candidate, string Decision, string Reason, string Actor, DateTimeOffset Time);

/// <summary>Uses the established queue's single attempt slot for explicit review operations and crash reconciliation.</summary>
public interface IReviewExecutor
{
    /// <summary>Runs the exact persisted logical action under the existing owner and mutation gates.</summary>
    Task ExecuteAsync(QueueAttempt attempt, CancellationToken cancellationToken);
    /// <summary>Observes existing effects without automatically resending a validator or ref update.</summary>
    Task ReconcileAsync(QueueAttempt attempt, CancellationToken cancellationToken);
    /// <summary>Rejects successors whose frozen base or declared integrated predecessor is no longer usable.</summary>
    Task CheckDependenciesAsync(QueueTask task, CancellationToken cancellationToken);
}
