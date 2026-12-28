namespace GeoPortal.Application.Geospatial;

public enum ConversionAttemptOutcome
{
    ExecutionFailed,
    OutputObserved,
    InvalidInput,
    InputUnavailable,
    InterchangeLimitExceeded,
    Cancelled,
    TimedOut,
    OutputLimitExceeded,
    MissingOutput,
    AlreadyStarted,
    TopologyRejected,
    StagedVerified,
    VerificationFailed
}

public readonly record struct ConversionAttemptResult(
    ConversionAttemptOutcome Outcome, string? ValidationCode = null, long OutputBytes = 0);

/// <summary>Runs an isolated synthetic attempt. Only the synthetic staging path retains output for verification.</summary>
public sealed class GeoJsonConversionAttempt
{
    public const int MaximumOutputBytes = 64 * 1024 * 1024;
    private const int MaximumInterchangeBytes = 64 * 1024 * 1024;

    private readonly IGeoJsonInputValidator _validator;
    private readonly IGeoJsonConversionExecutor _executor;
    private readonly TimeProvider _timeProvider;
    private int _started;

    public GeoJsonConversionAttempt(
        IGeoJsonInputValidator validator, IGeoJsonConversionExecutor executor, TimeProvider? timeProvider = null)
    {
        _validator = validator;
        _executor = executor;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<ConversionAttemptResult> RunAsync(Stream input, CancellationToken cancellationToken = default) =>
        RunCoreAsync(input, null, cancellationToken);

    public Task<ConversionAttemptResult> RunStagedAsync(Stream input, IPrivateGeoPackageStaging staging,
        CancellationToken cancellationToken = default) => RunCoreAsync(input, staging, cancellationToken);

    private async Task<ConversionAttemptResult> RunCoreAsync(Stream input, IPrivateGeoPackageStaging? staging,
        CancellationToken cancellationToken)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            return new(ConversionAttemptOutcome.AlreadyStarted);

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60), _timeProvider);
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        var token = processing.Token;
        using var interchange = new MemoryStream();
        using var boundedInput = new BoundedWriteStream(interchange, MaximumInterchangeBytes, token);
        using var buffer = staging is null ? null : new MemoryStream();
        using var output = new BoundedWriteStream((Stream?)buffer ?? Stream.Null, MaximumOutputBytes, token);
        var validating = true;

        try
        {
            token.ThrowIfCancellationRequested();
            await _validator.ValidateAsync(input, boundedInput, token);
            token.ThrowIfCancellationRequested();
            if (boundedInput.LimitExceeded)
                return new(ConversionAttemptOutcome.InterchangeLimitExceeded);
            if (interchange.Length == 0)
                return new(ConversionAttemptOutcome.InputUnavailable);

            validating = false;
            using var normalised = new MemoryStream(interchange.GetBuffer(), 0, (int)interchange.Length, writable: false);
            var outcome = await _executor.ExecuteAsync(normalised, output, token);
            token.ThrowIfCancellationRequested();

            if (output.LimitExceeded)
                return new(ConversionAttemptOutcome.OutputLimitExceeded);

            if (staging is not null && outcome == ConversionExecutionOutcome.Succeeded && output.BytesWritten > 0)
            {
                buffer!.Position = 0;
                var result = await staging.StageAndVerifyAsync(buffer, token);
                token.ThrowIfCancellationRequested();
                return result.Verified
                    ? new(ConversionAttemptOutcome.StagedVerified, OutputBytes: output.BytesWritten)
                    : new(ConversionAttemptOutcome.VerificationFailed, result.FailureCode);
            }

            return outcome switch
            {
                ConversionExecutionOutcome.TimedOut => new(ConversionAttemptOutcome.TimedOut),
                ConversionExecutionOutcome.Succeeded when output.BytesWritten == 0 =>
                    new(ConversionAttemptOutcome.MissingOutput),
                ConversionExecutionOutcome.Succeeded =>
                    new(ConversionAttemptOutcome.OutputObserved, OutputBytes: output.BytesWritten),
                _ => new(ConversionAttemptOutcome.ExecutionFailed)
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(ConversionAttemptOutcome.Cancelled);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested)
        {
            return new(ConversionAttemptOutcome.TimedOut);
        }
        catch (InvalidGeoJsonInputException error) when (validating && !token.IsCancellationRequested)
        {
            return new(ConversionAttemptOutcome.InvalidInput, error.Code);
        }
        catch (InvalidGeoJsonTopologyException error) when (validating && !token.IsCancellationRequested)
        {
            return new(ConversionAttemptOutcome.TopologyRejected, error.Code);
        }
        catch (Exception error) when (error is IOException or OperationCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
                return new(ConversionAttemptOutcome.Cancelled);
            if (deadline.IsCancellationRequested)
                return new(ConversionAttemptOutcome.TimedOut);
            if (boundedInput.LimitExceeded)
                return new(ConversionAttemptOutcome.InterchangeLimitExceeded);
            if (output.LimitExceeded)
                return new(ConversionAttemptOutcome.OutputLimitExceeded);

            return new(validating ? ConversionAttemptOutcome.InputUnavailable : ConversionAttemptOutcome.ExecutionFailed);
        }
    }

    // Single writer. Borrowed streams remain owned by the attempt.
    private sealed class BoundedWriteStream(Stream destination, long limit, CancellationToken attemptToken) : Stream
    {
        public long BytesWritten { get; private set; }
        public bool LimitExceeded { get; private set; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() => attemptToken.ThrowIfCancellationRequested();

        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            CheckLimit(buffer.Length);
            destination.Write(buffer);
            BytesWritten += buffer.Length;
        }

        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CheckLimit(buffer.Length);
            await destination.WriteAsync(buffer, attemptToken);
            BytesWritten += buffer.Length;
        }

        private void CheckLimit(int count)
        {
            attemptToken.ThrowIfCancellationRequested();
            LimitExceeded |= count > limit - BytesWritten;
            if (LimitExceeded)
                throw new IOException("The attempt byte limit was exceeded.");
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
