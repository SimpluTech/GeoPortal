using System.Security.Cryptography;
using System.Text.Json;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Storage;

namespace GeoPortal.UnitTests;

public sealed class DevelopmentManifestProcessorTests
{
    private static readonly byte[] Content = "synthetic test stream"u8.ToArray();
    private static readonly ConversionJobClaim Claim =
        new(Guid.NewGuid(), Guid.NewGuid(), "geojson", "dxf", 1, Guid.NewGuid(), DateTime.UtcNow.AddMinutes(1),
            GeoPortal.Domain.Enums.ConversionJobKind.SyntheticManifest);

    [Fact]
    public async Task Genuine_job_is_rejected_before_reading_or_writing()
    {
        var output = new CapturingOutput();
        var processor = new DevelopmentManifestProcessor(new Input(Stream.Null), output, new());
        var claim = Claim with { Kind = GeoPortal.Domain.Enums.ConversionJobKind.GeoJsonDxfDegreesV1 };
        var result = await processor.ProcessAsync(claim, CancellationToken.None);
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, "unsupported_job_kind"), result);
        Assert.Null(output.Bytes);
    }

    [Fact]
    public async Task Manifest_contains_only_bounded_metadata_and_an_independent_digest()
    {
        var output = new CapturingOutput();
        var processor = new DevelopmentManifestProcessor(new Input(new MemoryStream(Content)), output, new());
        var result = await processor.ProcessAsync(Claim, CancellationToken.None);
        Assert.Equal(ProcessingOutcome.Completed, result.Outcome);
        Assert.EndsWith("/result.json", result.Output!.Key);
        using var json = JsonDocument.Parse(output.Bytes!);
        var manifest = json.RootElement;
        Assert.Equal(1, manifest.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("dxf", manifest.GetProperty("requestedTargetFormat").GetString());
        Assert.Equal(Content.Length, manifest.GetProperty("inputByteCount").GetInt64());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Content)), manifest.GetProperty("inputSha256").GetString());
        Assert.DoesNotContain(Claim.LeaseToken.ToString("N"), manifest.GetRawText());
        Assert.DoesNotContain("synthetic test stream", manifest.GetRawText());
    }

    [Theory]
    [InlineData(true, "storage_permission_denied")]
    [InlineData(false, "storage_io_uncertain")]
    public async Task Injected_read_failures_are_redacted_and_retryable(bool permission, string code)
    {
        var output = new CapturingOutput();
        var stream = new CallbackStream(_ => throw (permission ? new UnauthorizedAccessException("synthetic path") :
            new IOException("synthetic path")));
        var result = await new DevelopmentManifestProcessor(new Input(stream), output, new())
            .ProcessAsync(Claim, CancellationToken.None);
        Assert.Equal(new ProcessingResult(ProcessingOutcome.RetryableFailure, code), result);
        Assert.Null(output.Bytes);
    }

    [Theory]
    [InlineData(5, "input_limit_exceeded")]
    [InlineData(100, "input_size_mismatch")]
    public async Task Read_is_bounded_even_if_the_stream_grows_after_open(int limit, string code)
    {
        var output = new CapturingOutput();
        var processor = new DevelopmentManifestProcessor(new Input(new MemoryStream(Content), 4), output,
            new DevelopmentManifestOptions { MaximumInputBytes = limit });
        var result = await processor.ProcessAsync(Claim, CancellationToken.None);
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, code), result);
        Assert.Null(output.Bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_reaches_streaming_and_output_writing(bool writing)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async ValueTask<int> Block(CancellationToken token)
        {
            entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return 0;
        }

        var output = new CapturingOutput(writing ? async token => { await Block(token); } : null);
        Stream stream = writing ? new MemoryStream(Content) : new CallbackStream(Block);
        var task = new DevelopmentManifestProcessor(new Input(stream), output, new()).ProcessAsync(Claim, cancel.Token);
        await entered.Task.WaitAsync(deadline.Token);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
        Assert.Null(output.Bytes);
    }

    private sealed class Input(Stream stream, long? size = null) : IManagedJobInput
    {
        public Task<ManagedJobInput> OpenAsync(ConversionJobClaim claim, CancellationToken cancellationToken) =>
            Task.FromResult(new ManagedJobInput(stream, size ?? Content.Length));
    }

    private sealed class CallbackStream(Func<CancellationToken, ValueTask<int>> callback) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            callback(cancellationToken);
    }

    private sealed class CapturingOutput(Func<CancellationToken, Task>? beforeWrite = null) : IPrivateJobOutputStorage
    {
        public byte[]? Bytes { get; private set; }
        public async Task<PrivateJobOutput> PlaceAsync(JobOwnership owner, ReadOnlyMemory<byte> manifest,
            CancellationToken cancellationToken)
        {
            if (beforeWrite is not null)
                await beforeWrite(cancellationToken);
            Bytes = manifest.ToArray();
            return new PrivateJobOutput(owner);
        }
        public void DiscardUnsubmitted(PrivateJobOutput output) => throw new NotSupportedException();
    }
}
