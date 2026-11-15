// IMPORTANT: This script must comply with GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsTechnicalTechnique.md and folder placement rules in GeurtsGameForgeCommandments/GeurtsTechniques/GeurtsFolderStructureTechnique.md.
namespace GeurtsGameForge.GitFlow;

public sealed partial class QueueRunner
{
    private readonly SemaphoreSlim _reviewAdmission = new(1, 1);

    /// <summary>Executes a deliberately approved stage through the existing owner/attempt/job infrastructure, never a parallel runner.</summary>
    public async Task ExecuteReviewAsync(ReviewOperation operation, CancellationToken cancellationToken = default)
    {
        if (_review is null) throw new IOException("Review executor unavailable.");
        if (!await _reviewAdmission.WaitAsync(0, cancellationToken)) throw new IOException("A review operation is already being admitted.");
        try
        {
            Pause(); EnsureOwner();
            if (_store.Active() is not null || _journal.Pending() is not null) throw new IOException("Finish/reconcile the current attempt before review execution.");
            if (_generation == 0) _generation = _store.Own(_session, false);
            var attempt = _store.ClaimReview(operation, _session, _generation, _preferences);
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _lifetime.Token); _activeCancellation = cancellation;
            OperationJournal.QueueScope.Value = attempt.Identifier;
            OwnedChildProcess.BeforeResume.Value = evidence => _store.ProcessStarted(attempt, evidence);
            try
            {
                await _journal.PendingAsync(new(_store.DatabasePath, attempt.Identifier, _session, _generation));
                await _review.ExecuteAsync(attempt, cancellation.Token);
                if (_store.Active() is null) _journal.ClearPending(attempt.Identifier);
            }
            catch (Exception exception)
            {
                Failure = DiagnosticLog.Redact(exception.Message);
                try { await RecoverAttemptAsync(attempt); }
                catch (Exception recovery) { Failure += " Recovery barrier: " + DiagnosticLog.Redact(recovery.Message); }
                throw new IOException(Failure, exception);
            }
            finally { _activeCancellation = null; OperationJournal.QueueScope.Value = null; OwnedChildProcess.BeforeResume.Value = null; Changed?.Invoke(); }
        }
        finally { _reviewAdmission.Release(); }
    }
}
