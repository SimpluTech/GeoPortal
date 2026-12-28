using GeoPortal.Application.Geospatial;

namespace GeoPortal.UnitTests;

public sealed class GeoJsonConversionAttemptTests
{
    [Theory]
    [InlineData(ConversionExecutionOutcome.Succeeded, 0, ConversionAttemptOutcome.MissingOutput)]
    [InlineData(ConversionExecutionOutcome.Failed, 1, ConversionAttemptOutcome.ExecutionFailed)]
    [InlineData(ConversionExecutionOutcome.TimedOut, 1, ConversionAttemptOutcome.TimedOut)]
    [InlineData(ConversionExecutionOutcome.Succeeded, 1, ConversionAttemptOutcome.OutputObserved)]
    public async Task ClassifiesExecutorResult(
        ConversionExecutionOutcome execution, int bytes, ConversionAttemptOutcome expected)
    {
        var attempt = Create(async (_, output, token) =>
        {
            await output.WriteAsync(new byte[bytes], token);
            return execution;
        });

        var result = await attempt.RunAsync(Stream.Null);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(expected == ConversionAttemptOutcome.OutputObserved ? bytes : 0, result.OutputBytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnforcesInclusiveOutputLimitEvenIfExecutorReportsSuccess(bool exceed)
    {
        var result = await Create((_, output, _) =>
        {
            var block = new byte[1024 * 1024];
            for (var offset = 0; offset < GeoJsonConversionAttempt.MaximumOutputBytes; offset += block.Length)
                output.Write(block);

            if (exceed)
                Assert.Throws<IOException>(() => output.WriteByte(1));
            return Task.FromResult(ConversionExecutionOutcome.Succeeded);
        }).RunAsync(Stream.Null);

        var expected = exceed
            ? new ConversionAttemptResult(ConversionAttemptOutcome.OutputLimitExceeded)
            : new ConversionAttemptResult(ConversionAttemptOutcome.OutputObserved,
                OutputBytes: GeoJsonConversionAttempt.MaximumOutputBytes);
        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task CallerCancellationDiscardsPartialOutput()
    {
        using var cancellation = new CancellationTokenSource();
        var result = await Create((_, output, token) =>
        {
            output.WriteByte(1);
            cancellation.Cancel();
            Assert.True(token.IsCancellationRequested);
            return Task.FromResult(ConversionExecutionOutcome.Succeeded);
        }).RunAsync(Stream.Null, cancellation.Token);

        Assert.Equal(new(ConversionAttemptOutcome.Cancelled), result);
    }

    [Fact]
    public async Task DeadlineCancelsExecutionAndWaitsForTeardown()
    {
        var clock = new ManualTimeProvider();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var attempt = Create(async (_, output, token) =>
        {
            output.WriteByte(1);
            using var registration = token.Register(() => cancelled.SetResult());
            entered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return ConversionExecutionOutcome.Succeeded;
        }, clock);

        var running = attempt.RunAsync(Stream.Null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            clock.Expire();
            await cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(running.IsCompleted);
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal(new(ConversionAttemptOutcome.TimedOut), await running);
    }

    [Fact]
    public async Task CancellationDuringVerificationOverridesLateSuccess()
    {
        using var stop = new CancellationTokenSource();
        var attempt = Create((_, output, _) =>
        {
            output.WriteByte(42);
            return Task.FromResult(ConversionExecutionOutcome.Succeeded);
        });
        var result = await attempt.RunStagedAsync(Stream.Null, new CancellingStage(stop), stop.Token);
        Assert.Equal(new(ConversionAttemptOutcome.Cancelled), result);
        Assert.Equal(ConversionAttemptOutcome.AlreadyStarted, (await attempt.RunAsync(Stream.Null)).Outcome);
    }

    private sealed class CancellingStage(CancellationTokenSource stop) : IPrivateGeoPackageStaging
    {
        public Task<GeoPackageVerificationResult> StageAndVerifyAsync(Stream source, CancellationToken token)
        {
            Assert.Equal(42, source.ReadByte());
            stop.Cancel();
            Assert.True(token.IsCancellationRequested);
            return Task.FromResult(new GeoPackageVerificationResult(null, 1));
        }
    }

    private static GeoJsonConversionAttempt Create(
        Func<Stream, Stream, CancellationToken, Task<ConversionExecutionOutcome>> execute,
        TimeProvider? clock = null) => new(new Validator(), new Executor(execute), clock);

    private sealed class Validator : IGeoJsonInputValidator
    {
        public Task ValidateAsync(Stream input, Stream interchange, CancellationToken token) =>
            interchange.WriteAsync(new byte[] { 1 }, token).AsTask();
    }

    private sealed class Executor(Func<Stream, Stream, CancellationToken, Task<ConversionExecutionOutcome>> execute)
        : IGeoJsonConversionExecutor
    {
        public Task<ConversionExecutionOutcome> ExecuteAsync(Stream input, Stream output, CancellationToken token) =>
            execute(input, output, token);
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private Action? _expire;

        public void Expire() => _expire!();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Assert.Equal(TimeSpan.FromSeconds(60), dueTime);
            _expire = () => callback(state);
            return new NoOpTimer();
        }

        private sealed class NoOpTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
