// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text;
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Shares M2 Git, M3 ownership and M4 actual-result services for revision-bound validation and integration.</summary>
public sealed partial class ReviewWorkflow(QueueStore store, GitClient git, RepositoryOperations operations, OperationJournal journal,
    AgentScope scope, CodexAdapter adapter, ApplicationPreferences preferences) : IReviewExecutor
{
    internal static Action<string>? TestBoundary;
    private readonly string _reviewSession = Guid.NewGuid().ToString("N");
    private string ReviewActor => Environment.UserName + "/" + Environment.ProcessId + "/" + _reviewSession;
    public event Action? Changed;

    /// <summary>Applies explicit Git preferences only between attempts; captured trust then invalidates stale decisions.</summary>
    public void UpdatePreferences(ApplicationPreferences value)
    {
        if (store.Active() is not null) throw new IOException("Wait for review execution/recovery before changing preferences.");
        value.Validate(); preferences = value;
    }

    /// <summary>Shows complete target-relative path/commit lists and a bounded actual text diff without external drivers.</summary>
    public async Task<string> CandidateDiffAsync(string identifier, CancellationToken cancellationToken = default)
    {
        var candidate = Record<IntegrationCandidate>("candidates", identifier, value => value.Identifier);
        var summary = "T " + candidate.Plan.Destination.Target + "\nH " + candidate.Plan.Source.Head + "\nC " + candidate.Commit + "\nAll introduced commits:\n"
            + await ReadAsync(candidate.Plan.Workspace, ["log", "--format=%H %s", candidate.Plan.Destination.Target + ".." + candidate.Commit], cancellationToken)
            + "\nActual target-relative paths:\n" + await ReadAsync(candidate.Plan.Workspace, ["diff", "--name-status", "--no-ext-diff", "--no-textconv", candidate.Plan.Destination.Target, candidate.Commit, "--"], cancellationToken)
            + "\nBinary/size summary:\n" + await ReadAsync(candidate.Plan.Workspace, ["diff", "--numstat", "--no-ext-diff", "--no-textconv", candidate.Plan.Destination.Target, candidate.Commit, "--"], cancellationToken)
            + "\nReview changed tests, policy, scripts and sensitive content. A warning scan is not proof of no secrets.\n";
        var preview = await git.RunAsync(candidate.Plan.Workspace, preferences, ["diff", "--no-ext-diff", "--no-textconv", "--no-color", candidate.Plan.Destination.Target, candidate.Commit, "--"], cancellationToken, new(SensitiveOutput: true, AllowTruncatedOutput: true));
        RepositoryOperations.Success(preview);
        return DiagnosticLog.Redact(summary + preview.StandardOutput[..Math.Min(64000, preview.StandardOutput.Length)] + (preview.StandardOutput.Length > 64000 ? "\n[Text preview limited to 64,000 characters; inspect remaining actual paths before approving]" : ""));
    }

    /// <summary>Loads one integrity-checked logical record; missing evidence never turns into an empty approval.</summary>
    private T Record<T>(string kind, string identifier, Func<T, string> key) where T : class => store.ReviewRecords<T>(kind).SingleOrDefault(value => key(value) == identifier) ?? throw new IOException("Missing " + kind + " evidence " + identifier);

    /// <summary>Reads actual immutable result ownership, including earlier agent attempts followed by later review stages.</summary>
    private (QueueTask Task, QueueAttempt Attempt, AgentRun Run) Result(string taskIdentifier)
    {
        var task = store.Task(taskIdentifier);
        if (task.Kind != "implementation" || task.State is not ("AWAITING_REVIEW" or "RUNNING" or "CANCEL_REQUESTED" or "BLOCKED")) throw new IOException("Select an inspected implementation result awaiting review.");
        var attempt = store.Attempts(taskIdentifier).LastOrDefault(value => value.ExecutionKind == "task" && store.AgentRun(value.Identifier) is not null) ?? throw new IOException("No owned M4 result exists.");
        var run = store.AgentRun(attempt.Identifier)!;
        if (attempt.Snapshot.Revision != task.Revision || run.ResultSnapshot.Length == 0 || run.ProviderOutcome is not ("completed" or "failed" or "interrupted") || store.Processes(attempt.Identifier).Any(value => !OwnedChildProcess.IsStopped(value))) throw new IOException("M4 result revision or process outcome remains unresolved.");
        return (task, attempt, run);
    }

    /// <summary>Inspects current H and retained changes for deliberate selection; it never stages, commits or edits M4 history.</summary>
    public async Task<ReviewedSource> ReviewSourceAsync(string taskIdentifier, CancellationToken cancellationToken = default)
    {
        var result = Result(taskIdentifier); var consent = result.Attempt.Snapshot.AgentConsent!;
        using var gate = journal.Acquire(result.Task.Repository);
        var repository = await operations.IdentityAsync(consent.Workspace, preferences, cancellationToken);
        await operations.EnsureSupportedAsync(repository, preferences, cancellationToken);
        var snapshot = await scope.SnapshotAsync(consent.Workspace, cancellationToken, consent.TaskArea, consent.ProtectedPaths);
        if (snapshot.Changes.Any(value => value.IsConflict || value.IndexStatus is not (' ' or '?' or '!'))) throw new IOException("Finish the separately reviewed M2 task commit first; staged/conflicted entries remain. Unrelated index entries are never silently included.");
        if (!await AncestorAsync(repository.Root, consent.BaseCommit, snapshot.Head, cancellationToken)) throw new IOException("Task commit does not retain its captured base history.");
        var tree = (await ReadAsync(repository.Root, ["rev-parse", snapshot.Head + "^{tree}"], cancellationToken)).Trim();
        var review = "Select existing task commit H after using Changes / reviewed staging and Commit staged changes. No automatic commit.\nH " + snapshot.Head + "\nTree " + tree + "\nOriginal M4 result " + JsonSerializer.Deserialize<AgentChangeSnapshot>(result.Run.ResultSnapshot)!.Identity
            + "\nCommitted changes from captured base:\n" + await ReadAsync(repository.Root, ["diff", "--no-ext-diff", "--no-textconv", "--name-status", consent.BaseCommit, snapshot.Head, "--"], cancellationToken)
            + "\nRetained uncommitted/untracked paths (excluded from H):\n" + string.Join('\n', snapshot.Changes.Select(value => value.Path));
        return new(Guid.NewGuid().ToString("N"), taskIdentifier, result.Task.Revision, result.Attempt.Identifier, JsonSerializer.Deserialize<AgentChangeSnapshot>(result.Run.ResultSnapshot)!.Identity,
            repository, consent.Workspace, JsonSerializer.Serialize(snapshot), snapshot.Head, tree, (await operations.TrustAsync(repository, preferences, cancellationToken)).Fingerprint, DiagnosticLog.Redact(review), DateTimeOffset.UtcNow);
    }

    /// <summary>Records an exact human-selected existing commit after rechecking real workspace and trust, without metadata writes.</summary>
    public async Task SelectSourceAsync(ReviewedSource reviewed, string confirmedHead, CancellationToken cancellationToken = default)
    {
        if (confirmedHead != reviewed.Head) throw new IOException("Confirm the complete displayed task commit H.");
        using var gate = journal.Acquire(reviewed.Repository);
        await CheckSourceAsync(reviewed, cancellationToken);
        store.AppendReview("sources", reviewed.Identifier, reviewed.TaskIdentifier, reviewed with { Actor = ReviewActor, SelectedAt = DateTimeOffset.UtcNow });
    }

    /// <summary>Rejects amended tasks, replaced results, later source bytes or changed hook/signing configuration.</summary>
    private async Task CheckSourceAsync(ReviewedSource source, CancellationToken cancellationToken)
    {
        var result = Result(source.TaskIdentifier);
        if (result.Task.Revision != source.Revision || result.Attempt.Identifier != source.AgentAttempt || JsonSerializer.Deserialize<AgentChangeSnapshot>(result.Run.ResultSnapshot)!.Identity != source.AgentResult) throw new IOException("Task/result revision changed; select and review source again.");
        var consent = result.Attempt.Snapshot.AgentConsent!;
        var current = await scope.SnapshotAsync(source.Workspace, cancellationToken, consent.TaskArea, consent.ProtectedPaths);
        if (!SameWorkspace(current, JsonSerializer.Deserialize<AgentChangeSnapshot>(source.Snapshot)!) || current.Head != source.Head) throw new IOException("Source commit or retained content changed; review is stale.");
        if ((await operations.TrustAsync(source.Repository, preferences, cancellationToken)).Fingerprint != source.Trust) throw new IOException("Source hooks/signing/trust changed; renew review.");
    }

    /// <summary>Ignores unrelated shared ref additions while binding actual branch, index, files and retained metadata.</summary>
    internal static bool SameWorkspace(AgentChangeSnapshot left, AgentChangeSnapshot right) => left.Repository == right.Repository && left.Head == right.Head && left.Branch == right.Branch
        && left.IndexIdentity == right.IndexIdentity && JsonSerializer.Serialize(left.ContentHashes) == JsonSerializer.Serialize(right.ContentHashes) && JsonSerializer.Serialize(left.Metadata) == JsonSerializer.Serialize(right.Metadata);

    /// <summary>Uses content-free bounded Git diagnostics and supported argument arrays for exact object/ref operations.</summary>
    private async Task<string> ReadAsync(string root, string[] arguments, CancellationToken cancellationToken, bool mutation = false, string? input = null)
    {
        var result = await git.RunAsync(root, preferences, arguments, cancellationToken, new(Mutation: mutation, SensitiveOutput: true, Input: input));
        RepositoryOperations.Success(result); return result.StandardOutput;
    }

    /// <summary>Distinguishes a negative ancestry result from an unavailable/corrupt repository.</summary>
    private async Task<bool> AncestorAsync(string root, string before, string after, CancellationToken cancellationToken)
    {
        var result = await git.RunAsync(root, preferences, ["merge-base", "--is-ancestor", before, after], cancellationToken, new(SensitiveOutput: true));
        if (result.ExitCode is not (0 or 1)) RepositoryOperations.Success(result); return result.ExitCode == 0;
    }

    /// <summary>Creates one deliberate logical action; duplicate approval clicks cannot create a second dispatch.</summary>
    public ReviewOperation ApproveOperation(string taskIdentifier, string action, string subject, bool confirmed)
    {
        if (!confirmed || action is not ("prepare" or "validate" or "publish" or "integrate")) throw new IOException("Confirm the displayed exact review action first.");
        var subjectTask = action switch
        {
            "prepare" => Record<CandidatePlan>("candidate_plans", subject, value => value.Identifier).Source.TaskIdentifier,
            "validate" => Record<IntegrationCandidate>("candidates", Record<ValidationConsent>("validation_consents", subject, value => value.Identifier).Candidate, value => value.Identifier).Plan.Source.TaskIdentifier,
            "publish" => Record<IntegrationCandidate>("candidates", Record<PublicationConsent>("publication_consents", subject, value => value.Identifier).Candidate, value => value.Identifier).Plan.Source.TaskIdentifier,
            "integrate" => Record<IntegrationCandidate>("candidates", Record<IntegrationApproval>("integration_approvals", subject, value => value.Identifier).Candidate, value => value.Identifier).Plan.Source.TaskIdentifier,
            _ => throw new IOException("Unsupported review action.")
        };
        if (subjectTask != taskIdentifier || store.Task(taskIdentifier).State != "AWAITING_REVIEW") throw new IOException("Review subject belongs to another task or no longer awaits this explicit stage.");
        if (store.ReviewRecords<ReviewOperation>("operations", taskIdentifier).Any(value => value.Action == action && value.Subject == subject)) throw new IOException("This exact decision already has an operation; reconcile it rather than replaying.");
        var operation = new ReviewOperation(Guid.NewGuid().ToString("N"), taskIdentifier, action, subject, "APPROVED", UpdatedAt: DateTimeOffset.UtcNow, Actor: ReviewActor);
        store.AppendReview("operations", operation.Identifier, taskIdentifier, operation); return operation;
    }

    /// <summary>Retains a decline/request-changes decision without launching a model, discarding work or satisfying integration.</summary>
    public void RecordReviewDecision(string taskIdentifier, string candidate, string decision, string reason)
    {
        if (decision is not ("decline" or "request_changes") || string.IsNullOrWhiteSpace(reason)) throw new IOException("Supply an explicit review decision and reason.");
        var selected = Record<IntegrationCandidate>("candidates", candidate, value => value.Identifier);
        if (selected.Plan.Source.TaskIdentifier != taskIdentifier || selected.Plan.Source.Revision != store.Task(taskIdentifier).Revision) throw new IOException("Review decision belongs to another task/revision.");
        var value = new ReviewDecision(Guid.NewGuid().ToString("N"), candidate, decision, DiagnosticLog.Redact(reason), ReviewActor, DateTimeOffset.UtcNow);
        store.AppendReview("decisions", value.Identifier, taskIdentifier, value);
    }
}
