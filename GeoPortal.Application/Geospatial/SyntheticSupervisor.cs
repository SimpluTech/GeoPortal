namespace GeoPortal.Application.Geospatial;

public enum SyntheticAttemptState
{
    Created, Running, Closed, Verified, Failed, Cancelled, Quarantined
}

public sealed record SyntheticAttemptResult(SyntheticAttemptState State, FixtureTransferOutcome? Outcome = null);

/// <summary>One in-memory generation. Only the trusted producer may report closure.</summary>
public sealed class SyntheticSupervisor
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _revoked = new();
    private SyntheticAttemptResult _current = new(SyntheticAttemptState.Created);

    public Guid Generation { get; } = Guid.NewGuid();
    public SyntheticAttemptResult Current { get { lock (_gate) return _current; } }

    public bool TryStart(Guid generation)
    {
        lock (_gate)
        {
            if (generation != Generation || _current.State != SyntheticAttemptState.Created)
                return false;
            _current = new(SyntheticAttemptState.Running);
            return true;
        }
    }

    public bool TryCancel(Guid generation)
    {
        lock (_gate)
        {
            if (generation != Generation || _current.State is not (SyntheticAttemptState.Created
                or SyntheticAttemptState.Running or SyntheticAttemptState.Closed))
                return false;
            _current = new(SyntheticAttemptState.Cancelled, FixtureTransferOutcome.Cancelled);
        }

        // Revoke before notifying the transfer. Never run its callbacks under the state lock.
        _revoked.Cancel();
        return true;
    }

    /// <summary>Null means stale or already consumed. Await teardown even after revocation.</summary>
    public async Task<SyntheticAttemptResult?> TryCompleteAsync(Guid generation, IClosedFixtureTransfer transfer,
        Stream? geoJson = null, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            if (generation != Generation || _current.State != SyntheticAttemptState.Running)
                return null;
            _current = new(SyntheticAttemptState.Closed);
        }

        using var processing = CancellationTokenSource.CreateLinkedTokenSource(_revoked.Token, cancellationToken);
        FixtureTransferResult result;
        try
        {
            processing.Token.ThrowIfCancellationRequested();
            result = await transfer.TransferAsync(geoJson, processing.Token);
        }
        catch (OperationCanceledException) when (processing.IsCancellationRequested)
        {
            result = new(FixtureTransferOutcome.Cancelled);
        }
        catch (Exception)
        {
            // An adapter that escaped without a result did not confirm its cleanup.
            result = new(FixtureTransferOutcome.Failed);
        }

        lock (_gate)
        {
            var outcome = result.Outcome;
            if (outcome is FixtureTransferOutcome.CleanupFailed or FixtureTransferOutcome.Failed ||
                outcome == FixtureTransferOutcome.StagingFailed &&
                result.FailureCode is "staging_not_empty" or "staging_unavailable")
                return _current = new(SyntheticAttemptState.Quarantined, outcome);

            if (_current.State == SyntheticAttemptState.Cancelled || cancellationToken.IsCancellationRequested ||
                outcome == FixtureTransferOutcome.Cancelled)
                return _current = new(SyntheticAttemptState.Cancelled, FixtureTransferOutcome.Cancelled);

            var expected = geoJson is null ? FixtureTransferOutcome.StructuralMatch : FixtureTransferOutcome.FidelityMatch;
            return _current = new(outcome == expected ? SyntheticAttemptState.Verified : SyntheticAttemptState.Failed,
                outcome);
        }
    }
}
