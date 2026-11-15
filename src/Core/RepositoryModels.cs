// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

/// <summary>Captures canonical shared-repository and per-worktree identities independently.</summary>
public sealed record RepositoryIdentity(string Root, string CommonDirectory, string GitDirectory);

/// <summary>Describes a bounded text-only preview; content never enters routine diagnostic logs.</summary>
public sealed record FilePreview(string Path, string Comparison, string Text);

/// <summary>Captures a scope-specific trust review; the fingerprint is rechecked before every explicit write.</summary>
public sealed record TrustReview(RepositoryIdentity Repository, string Fingerprint, string Summary);

/// <summary>Stores a complete reviewed operation without storing source contents, credentials or executable task text.</summary>
public sealed record GitOperationPlan(string Identifier, string Kind, RepositoryIdentity Repository,
    string Branch, string? Head, string Index, string StateFingerprint, string TrustFingerprint,
    string[] Paths, string Argument, string BaseCommit, string Destination, string Label, string Summary, string WorkingFingerprint = "");

/// <summary>Retains a versioned intent and actual result for explicit reconciliation rather than automatic replay.</summary>
public sealed record OperationRecord(int SchemaVersion, GitOperationPlan Plan, string State,
    string Detail, string? ResultCommit = null, DateTimeOffset? UpdatedAt = null);

/// <summary>Persists the minimum identity of a deliberately created or adopted task workspace.</summary>
public sealed record WorkspaceRecord(int SchemaVersion, RepositoryIdentity Repository,
    string Branch, string BaseCommit, string Path, string Label);
