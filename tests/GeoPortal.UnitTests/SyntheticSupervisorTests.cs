using GeoPortal.Application.Geospatial;
using static GeoPortal.Application.Geospatial.SyntheticAttemptState;

namespace GeoPortal.UnitTests;

public sealed class SyntheticSupervisorTests
{
    private sealed class Transfer : IClosedFixtureTransfer
    {
        public TaskCompletionSource<FixtureTransferResult> Finish { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public CancellationToken Token { get; private set; }
        public int Calls { get; private set; }

        public Task<FixtureTransferResult> TransferAsync(Stream? geoJson, CancellationToken cancellationToken)
        {
            Calls++;
            Token = cancellationToken;
            return Finish.Task;
        }
    }

    [Fact]
    public async Task OnlyCurrentRunningGenerationCanCompleteOnce()
    {
        var attempt = new SyntheticSupervisor();
        var id = attempt.Generation;
        var stale = new SyntheticSupervisor().Generation;
        var transfer = new Transfer();
        Assert.Equal(Created, attempt.Current.State);
        Assert.Null(await attempt.TryCompleteAsync(id, transfer));
        Assert.False(attempt.TryStart(stale));
        Assert.True(attempt.TryStart(id));
        Assert.False(attempt.TryStart(id));
        Assert.Equal(Running, attempt.Current.State);
        Assert.False(attempt.TryCancel(stale));
        Assert.Null(await attempt.TryCompleteAsync(stale, transfer));
        var pending = attempt.TryCompleteAsync(id, transfer);
        Assert.Equal(Closed, attempt.Current.State);
        Assert.Null(await attempt.TryCompleteAsync(id, transfer));
        transfer.Finish.SetResult(new(FixtureTransferOutcome.StructuralMatch));
        Assert.Equal(Verified, (await pending)!.State);
        Assert.Null(await attempt.TryCompleteAsync(id, transfer));
        Assert.False(attempt.TryCancel(id));
        Assert.Equal(1, transfer.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellationBeforeClosureRevokesGeneration(bool start)
    {
        var attempt = new SyntheticSupervisor();
        var id = attempt.Generation;
        if (start)
            Assert.True(attempt.TryStart(id));
        Assert.True(attempt.TryCancel(id));
        Assert.False(attempt.TryStart(id));
        Assert.Null(await attempt.TryCompleteAsync(id, new Transfer()));
        Assert.Equal(Cancelled, attempt.Current.State);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task RevocationRejectsLateSuccessButRetainsCleanupEvidence(bool external, bool cleanupFailed)
    {
        var attempt = new SyntheticSupervisor();
        var id = attempt.Generation;
        using var stop = new CancellationTokenSource();
        var transfer = new Transfer();
        Assert.True(attempt.TryStart(id));
        var pending = attempt.TryCompleteAsync(id, transfer, cancellationToken: stop.Token);
        if (external)
            stop.Cancel();
        else
            Assert.True(attempt.TryCancel(id));
        Assert.True(transfer.Token.IsCancellationRequested);
        Assert.False(pending.IsCompleted);
        transfer.Finish.SetResult(new(cleanupFailed ? FixtureTransferOutcome.CleanupFailed :
            FixtureTransferOutcome.StructuralMatch));
        Assert.Equal(cleanupFailed ? Quarantined : Cancelled, (await pending)!.State);
        Assert.Null(await attempt.TryCompleteAsync(id, transfer));
    }

    [Theory]
    [InlineData(FixtureTransferOutcome.SourceRejected)]
    [InlineData(FixtureTransferOutcome.VerificationFailed)]
    [InlineData(FixtureTransferOutcome.AlreadyConsumed)]
    [InlineData(FixtureTransferOutcome.StructuralMatch)]
    public async Task FailureOrInsufficientVerificationCannotSucceed(FixtureTransferOutcome outcome)
    {
        var attempt = new SyntheticSupervisor();
        var transfer = new Transfer();
        transfer.Finish.SetResult(new(outcome));
        Assert.True(attempt.TryStart(attempt.Generation));
        var result = await attempt.TryCompleteAsync(attempt.Generation, transfer, Stream.Null);
        Assert.Equal(new SyntheticAttemptResult(Failed, outcome), result);
    }

    [Fact]
    public async Task UnconfirmedTeardownQuarantinesGeneration()
    {
        var attempt = new SyntheticSupervisor();
        var transfer = new Transfer();
        transfer.Finish.SetException(new IOException());
        Assert.True(attempt.TryStart(attempt.Generation));
        Assert.Equal(Quarantined, (await attempt.TryCompleteAsync(attempt.Generation, transfer))!.State);
        Assert.False(attempt.TryStart(attempt.Generation));
    }
}
