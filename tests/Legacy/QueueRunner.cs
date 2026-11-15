// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
using System.Text.Json;

namespace GeurtsGameForge.GitFlow;

/// <summary>Runs only the two fixed built-ins under durable claims and shared ownership, never arbitrary task commands.</summary>
public sealed partial class QueueRunner : IDisposable
{
    internal static Action<string>? TestBoundary;
    private readonly QueueStore _store;
    private readonly GitClient _git;
    private readonly RepositoryOperations _operations;
    private readonly OperationJournal _journal;
    private readonly IImplementationExecutor? _implementation;
    private readonly IReviewExecutor? _review;
    private ApplicationPreferences _preferences;
    private readonly DiagnosticLog _diagnostics;
    private readonly SemaphoreSlim _wake = new(0, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _activeCancellation;
    private IDisposable? _ownership;
    private Task? _loop;
    private long _generation;
    private readonly string _session = Guid.NewGuid().ToString("N");
    public event Action? Changed;
    public string Failure { get; private set; } = "";
    internal Task Completion => _loop ?? Task.CompletedTask;

    /// <summary>Constructs an idle runner and persists startup hold without acquiring a repository or running a command.</summary>
    public QueueRunner(QueueStore store, GitClient git, RepositoryOperations operations, OperationJournal journal, ApplicationPreferences preferences, DiagnosticLog diagnostics, IImplementationExecutor? implementation = null, IReviewExecutor? review = null)
    {
        _store = store; _git = git; _operations = operations; _journal = journal; _preferences = preferences; _diagnostics = diagnostics; _implementation = implementation; _review = review;
        store.StartupHold();
    }

    /// <summary>Acquires the supported per-user owner and requires prior-store recovery before resuming.</summary>
    private void EnsureOwner()
    {
        _ownership ??= _journal.AcquireRunner();
        if (_journal.Pending() is { } pending && !string.Equals(pending.DatabasePath, _store.DatabasePath, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Recovery required in the prior owning store: " + pending.DatabasePath);
    }

    /// <summary>Explicit resume never clears uncertain outcomes, unreviewed plans or missing executor gates.</summary>
    public void Resume()
    {
        EnsureOwner();
        if (_generation > 0 && _store.Control("generation") == _generation.ToString() && _store.Control("startup_hold") == "false") { _store.Pause(false); _loop ??= Task.Run(LoopAsync); Wake(); Changed?.Invoke(); return; }
        if (_journal.Pending() is not null) throw new IOException("Reconcile shared recovery marker before resuming.");
        _generation = _store.Own(_session, true);
        _loop ??= Task.Run(LoopAsync);
        Wake(); Changed?.Invoke();
    }

    /// <summary>Persists the dispatch-boundary pause without pretending to suspend active Git execution.</summary>
    public void Pause(string? repository = null) { _store.Pause(true, repository); Changed?.Invoke(); }

    /// <summary>Applies explicit saved preferences only between attempts and leaves dispatch paused for renewed review.</summary>
    public void UpdatePreferences(ApplicationPreferences preferences)
    {
        Pause();
        if (_store.Active() is not null) throw new IOException("Wait for active queue reconciliation before changing execution preferences.");
        preferences.Validate(); _preferences = preferences;
    }

    /// <summary>Coalesces notifications; durable state remains the only admission authority.</summary>
    public void Wake() { if (_wake.CurrentCount == 0) { try { _wake.Release(); } catch (SemaphoreFullException) { } } }

    /// <summary>Combines durable scheduler gates with the installed implementation adapter's observed prerequisites.</summary>
    public IReadOnlyList<QueueEligibility> Eligibility() => _store.Eligibility(_implementation is not null).Select(value =>
    {
        if (value.Task.Kind != "implementation" || _implementation is null) return value;
        var reason = _implementation.Blocker(value.Task);
        return reason.Length == 0 ? value : value with { Eligible = false, Reason = reason };
    }).ToArray();

    /// <summary>Persists cancellation before signalling only the currently owned attempt's supported cancellation path.</summary>
    public void Cancel(string identifier)
    {
        _store.Cancel(identifier);
        if (_store.Active()?.TaskIdentifier == identifier) _activeCancellation?.Cancel();
        Wake(); Changed?.Invoke();
    }

    /// <summary>Schedules eligible independent tasks serially; blockers do not starve other ready records.</summary>
    private async Task LoopAsync()
    {
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                await _wake.WaitAsync(TimeSpan.FromSeconds(2), _lifetime.Token);
                if (_store.Control("paused") == "true" || _store.Control("startup_hold") == "true" || _store.Active() is not null) continue;
                foreach (var candidate in Eligibility().Where(value => value.Eligible))
                {
                    try
                    {
                        // Identity and approval checks precede claim, then the executor rechecks inside the shared mutation gate.
                        var actual = await _operations.IdentityAsync(candidate.Task.Repository.Root, _preferences, _lifetime.Token);
                        if (actual != candidate.Task.Repository) throw new IOException("Canonical repository identity changed; inspect the binding.");
                        if ((candidate.Task.Dependencies ?? []).Any(edge => _store.Task(edge.Predecessor).Kind == "implementation"))
                        {
                            if (_review is null) throw new IOException("Integration dependency verification unavailable; replan explicitly.");
                            await _review.CheckDependenciesAsync(candidate.Task, _lifetime.Token);
                        }
                        if (candidate.Task.Kind == "implementation") await _implementation!.PreflightAsync(candidate.Task, _lifetime.Token);
                        if (candidate.Task.Kind == "prepare_worktree")
                        {
                            using var admission = _journal.Acquire(actual);
                            await _operations.EnsureSupportedAsync(actual, _preferences, _lifetime.Token);
                            await _operations.EnsureQueueHeadlessAsync(actual, _preferences, _lifetime.Token);
                            if ((await _operations.TrustAsync(actual, _preferences, _lifetime.Token)).Fingerprint != candidate.Task.Approval!.TrustFingerprint) throw new IOException("Configuration/trust changed; review a new workspace approval.");
                        }
                        var resolvedBase = candidate.Task.AgentConsent?.BaseCommit ?? candidate.Task.Approval?.BaseCommit ?? (await _operations.OptionalAsync(actual.Root, _preferences, ["rev-parse", "--verify", "HEAD"], _lifetime.Token))?.Trim();
                        var attempt = _store.Claim(candidate.Task.Identifier, candidate.Task.RecordVersion, _session, _generation, _preferences, resolvedBase, _implementation is not null);
                        if (attempt is null) continue;
                        await ExecuteAsync(attempt); break;
                    }
                    catch (Exception exception) when (exception is not OperationCanceledException)
                    { Failure = DiagnosticLog.Redact(exception.Message); _store.HoldCandidate(candidate.Task.Identifier, candidate.Task.RecordVersion, Failure); _diagnostics.Write("ERROR", "Queue admission", Failure); Changed?.Invoke(); }
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (Exception exception) { Failure = DiagnosticLog.Redact(exception.Message); _diagnostics.Write("ERROR", "Queue halted", Failure); Changed?.Invoke(); }
    }

    /// <summary>Executes captured inspection or exact reviewed worktree preparation, with no network or agent route.</summary>
    private async Task ExecuteAsync(QueueAttempt attempt)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
        _activeCancellation = cancellation;
        OperationJournal.QueueScope.Value = attempt.Identifier;
        OwnedChildProcess.BeforeResume.Value = evidence => _store.ProcessStarted(attempt, evidence);
        try
        {
            await _journal.PendingAsync(new(_store.DatabasePath, attempt.Identifier, _session, _generation));
            TestBoundary?.Invoke("before_dispatch");
            Changed?.Invoke();
            if (_store.Task(attempt.TaskIdentifier).State == "CANCEL_REQUESTED") cancellation.Cancel();
            cancellation.Token.ThrowIfCancellationRequested();
            if (attempt.Snapshot.Kind == "inspect")
            {
                var snapshot = await _git.InspectAsync(new(attempt.TaskIdentifier, attempt.Snapshot.Title, attempt.Snapshot.Repository.Root), _preferences, cancellation.Token);
                TestBoundary?.Invoke("after_inspection");
                // Do not put source diff or task instructions in ordinary history; a bounded structured status is explicit evidence.
                _store.Finish(attempt, "SUCCEEDED", "Inspection completed; validation and integration not run", JsonSerializer.Serialize(snapshot));
            }
            else if (attempt.Snapshot.Kind == "prepare_worktree" && attempt.Snapshot.Approval is { } plan)
            {
                var result = await _operations.ExecuteAsync(plan, _preferences, plan.TrustFingerprint, cancellation.Token);
                TestBoundary?.Invoke("after_effect");
                _store.Finish(attempt, result.State == "SUCCEEDED" ? "SUCCEEDED" : result.State == "FAILED_NO_CHANGE" ? cancellation.IsCancellationRequested ? "CANCELLED" : "FAILED" : "BLOCKED", result.Detail, JsonSerializer.Serialize(result));
            }
            else if (attempt.Snapshot.Kind == "implementation" && _implementation is not null) await _implementation.ExecuteAsync(attempt, cancellation.Token);
            else throw new InvalidOperationException("Execution unavailable: no admitted executor");
            if (_store.Active() is null) _journal.ClearPending(attempt.Identifier);
        }
        catch (Exception exception)
        {
            // Any error after dispatch, including failed result persistence, is reconciled from actual journal/Git/job evidence.
            Failure = DiagnosticLog.Redact(exception.Message);
            try { await RecoverAttemptAsync(attempt); }
            catch (Exception recoveryFailure) { Failure += " Recovery barrier: " + DiagnosticLog.Redact(recoveryFailure.Message); }
            _diagnostics.Write("ERROR", "Queue [" + attempt.TaskIdentifier + "/" + attempt.Identifier + "] generation " + attempt.Generation, Failure, attempt.Snapshot.Repository.Root);
            if (exception is TimeoutException && attempt.Snapshot.Kind == "inspect" && _store.Task(attempt.TaskIdentifier).State == "FAILED" && attempt.Number < 3)
            {
                // Only read-only timeouts are classified transient; writes and unknown outcomes never auto-retry.
                _store.ClassifyTransient(attempt.TaskIdentifier);
                _store.Retry(attempt.TaskIdentifier, automatic: true);
            }
        }
        finally { OwnedChildProcess.BeforeResume.Value = null; OperationJournal.QueueScope.Value = null; _activeCancellation = null; Changed?.Invoke(); Wake(); }
    }

    /// <summary>Reconciles without replay under exclusive local ownership; a live job or unknown result retains capacity.</summary>
    public async Task ReconcileAsync()
    {
        EnsureOwner();
        if (_activeCancellation is not null) throw new IOException("Owned execution is still active; wait or request cancellation.");
        var active = _store.Active();
        if (active is not null)
        {
            try { await RecoverAttemptAsync(active); }
            catch (Exception exception)
            {
                _store.Finish(active, "BLOCKED", "Recovery barrier: " + DiagnosticLog.Redact(exception.Message), "No replay; owned job / Git evidence unresolved", true);
                Changed?.Invoke(); throw;
            }
        }
        else if (_journal.Pending() is { } pending)
        {
            // Result may have committed immediately before the process died while clearing the marker.
            var known = _store.Attempts().SingleOrDefault(value => value.Identifier == pending.AttemptIdentifier);
            if (known is null || _store.Task(known.TaskIdentifier).State is not ("SUCCEEDED" or "FAILED" or "CANCELLED" or "AWAITING_REVIEW")) throw new IOException("Unknown marker outcome; retain for inspection.");
            if (_store.Processes(known.Identifier).Any(evidence => !OwnedChildProcess.IsStopped(evidence))) throw new IOException("Owned process still exists; replacement refused.");
            _journal.ClearPending(pending.AttemptIdentifier);
        }
        Changed?.Invoke();
    }

    /// <summary>Classifies unfinished operations from kernel job and real Git evidence instead of guessing successful effects.</summary>
    private async Task RecoverAttemptAsync(QueueAttempt attempt)
    {
        if (_store.Active()?.Identifier != attempt.Identifier) return;
        var processes = _store.Processes(attempt.Identifier);
        if (processes.Any(evidence => !OwnedChildProcess.IsStopped(evidence))) throw new IOException("Owned execution still exists or child status is unknown; no replacement.");
        OperationJournal.QueueScope.Value = attempt.Identifier;
        var observer = OwnedChildProcess.BeforeResume.Value; OwnedChildProcess.BeforeResume.Value = null;
        try
        {
            var cancelled = _store.Task(attempt.TaskIdentifier).State == "CANCEL_REQUESTED";
            if (attempt.ExecutionKind == "review")
            {
                if (_review is null) throw new IOException("Review recovery unavailable; preserve the active barrier.");
                await _review.ReconcileAsync(attempt, CancellationToken.None);
            }
            else if (attempt.Snapshot.Kind == "implementation")
            {
                if (_implementation is null) throw new IOException("Implementation adapter unavailable for explicit recovery; no replay.");
                await _implementation.ReconcileAsync(attempt, CancellationToken.None);
            }
            else if (attempt.Snapshot.Kind == "inspect")
                _store.Finish(attempt, cancelled ? "CANCELLED" : "FAILED", "Interrupted read-only inspection; no successful observation was persisted", "Owned jobs stopped; no write executor", true);
            else
            {
                await _operations.ReconcileAsync(attempt.Snapshot.Repository, attempt.Preferences ?? _preferences, CancellationToken.None);
                var operation = _journal.Read(attempt.Snapshot.Repository).SingleOrDefault(value => value.Plan.Identifier == attempt.OperationIdentifier);
                if (operation?.State == "SUCCEEDED")
                {
                    var plan = attempt.Snapshot.Approval!;
                    var identity = await _operations.IdentityAsync(plan.Destination, attempt.Preferences ?? _preferences, CancellationToken.None);
                    RepositoryOperations.RejectLinks(plan.Destination);
                    var snapshot = await _git.InspectAsync(new(attempt.TaskIdentifier, "Recovery workspace", identity.Root), attempt.Preferences ?? _preferences, CancellationToken.None);
                    var source = await _git.InspectAsync(new(attempt.TaskIdentifier, "Recovery registration", plan.Repository.Root), attempt.Preferences ?? _preferences, CancellationToken.None);
                    if (OperationJournal.Canonical(identity.CommonDirectory) != OperationJournal.Canonical(plan.Repository.CommonDirectory) || OperationJournal.Canonical(identity.Root) != OperationJournal.Canonical(plan.Destination) || snapshot.Commit != plan.BaseCommit || snapshot.Branch != plan.Argument || snapshot.Changes.Count != 0 || !source.Worktrees.Any(worktree => OperationJournal.Canonical(worktree.Path) == OperationJournal.Canonical(identity.Root)))
                        throw new IOException("Worktree identity/base/registration or local edits changed; retain recovery barrier and unfinished work.");
                    _store.Finish(attempt, "SUCCEEDED", "Recovered verified workspace; no replay", JsonSerializer.Serialize(operation), true);
                }
                else if (operation?.State == "FAILED_NO_CHANGE" || operation is null)
                    _store.Finish(attempt, cancelled ? "CANCELLED" : "FAILED", "Verified no dispatched write/effect; new approval required before retry. " + Failure, "No write intent or unchanged reviewed state", true);
                else _store.Finish(attempt, "BLOCKED", "Unknown outcome: retained worktree/journal requires inspection; no replay", operation is null ? "No matching journal result" : JsonSerializer.Serialize(operation), true);
            }
            if (_store.Active() is null && _journal.Pending()?.AttemptIdentifier == attempt.Identifier) _journal.ClearPending(attempt.Identifier);
        }
        finally { OwnedChildProcess.BeforeResume.Value = observer; OperationJournal.QueueScope.Value = null; }
    }

    /// <summary>Persists pause and waits for truthful completion or supported cancellation before application exit.</summary>
    public async Task StopAsync(bool cancel)
    {
        Pause();
        if (cancel && _store.Active() is { } attempt) Cancel(attempt.TaskIdentifier);
        while (_activeCancellation is not null) await Task.Delay(50);
        if (_store.Active() is { } unresolved && _store.Processes(unresolved.Identifier).Any(evidence => !OwnedChildProcess.IsStopped(evidence)))
            throw new IOException("Owned execution has not been proved stopped. Keep the application open for inspection/cancellation; recovery capacity remains held.");
        _lifetime.Cancel(); Wake(); if (_loop is not null) await _loop;
    }

    /// <summary>Releases only local ownership; unfinished records and the shared recovery marker survive.</summary>
    public void Dispose()
    {
        _lifetime.Cancel(); _activeCancellation?.Cancel();
        var ownership = _ownership; _ownership = null;
        if (_loop is null || _loop.IsCompleted) ownership?.Dispose();
        else _ = _loop.ContinueWith(_ => ownership?.Dispose(), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }
}
