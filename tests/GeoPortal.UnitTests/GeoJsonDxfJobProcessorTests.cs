using System.Text;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Geospatial;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Geospatial;
using GeoPortal.Infrastructure.Jobs;
using GeoPortal.Infrastructure.Storage;

namespace GeoPortal.UnitTests;

public sealed class GeoJsonDxfJobProcessorTests
{
    private const string Valid = """{"type":"Feature","geometry":{"type":"Point","coordinates":[1,2]},"properties":null}""";

    private static readonly GeoJsonValidationService Validation = new(new GeoJsonStructureReader(),
        new NetTopologySuiteGeoJsonValidator());

    private static ConversionJobClaim Claim(ConversionJobKind kind = ConversionJobKind.GeoJsonDxfDegreesV1,
        string source = "geojson", string target = "dxf") =>
        new(Guid.NewGuid(), Guid.NewGuid(), source, target, 1, Guid.NewGuid(), DateTime.UtcNow.AddMinutes(1), kind);

    private sealed class Input(Func<ManagedJobInput> open) : IManagedJobInput
    {
        public int Opens { get; private set; }
        public Task<ManagedJobInput> OpenAsync(ConversionJobClaim claim, CancellationToken token)
        {
            Opens++;
            token.ThrowIfCancellationRequested();
            return Task.FromResult(open());
        }
    }

    private static Input Bytes(string text, long? declared = null) => new(() =>
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return new ManagedJobInput(new MemoryStream(bytes), declared ?? bytes.Length);
    });

    private static Task<ProcessingResult> Run(Input input, ConversionJobClaim? claim = null,
        CancellationToken token = default) =>
        new GeoJsonDxfJobProcessor(input, Validation).ProcessAsync(claim ?? Claim(), token);

    [Fact]
    public async Task Valid_input_ends_with_the_deterministic_terminal_outcome_and_no_output()
    {
        var result = await Run(Bytes(Valid));
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, "native_conversion_unavailable"), result);
        Assert.Null(result.Output);
    }

    [Theory]
    [InlineData("{not json", "invalid_json")]
    [InlineData("""{"type":"Feature","geometry":{"type":"Point","coordinates":[1,2,3]},"properties":null}""", "invalid_position")]
    [InlineData("""{"type":"Feature","geometry":{"type":"Point","coordinates":[1,91]},"properties":null}""", "invalid_coordinate")]
    [InlineData("""{"type":"Feature","geometry":{"type":"Polygon","coordinates":[[[0,0],[2,2],[2,0],[0,2],[0,0]]]},"properties":null}""", "invalid_topology")]
    public async Task Invalid_input_fails_permanently_with_the_validation_code(string json, string code)
    {
        var result = await Run(Bytes(json));
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, code), result);
        Assert.Null(result.Output);
    }

    [Fact]
    public async Task Collection_of_mixed_geometry_is_rejected()
    {
        const string mixed = """
            {"type":"FeatureCollection","features":[
            {"type":"Feature","geometry":{"type":"Point","coordinates":[1,2]},"properties":null},
            {"type":"Feature","geometry":{"type":"LineString","coordinates":[[1,2],[3,4]]},"properties":null}]}
            """;
        Assert.Equal("mixed_geometry", (await Run(Bytes(mixed))).FailureCode);
    }

    [Theory]
    [InlineData(ConversionJobKind.SyntheticManifest, "geojson", "dxf", "unsupported_job_kind")]
    [InlineData(ConversionJobKind.GeoJsonDxfDegreesV1, "geojson", "gpkg", "invalid_format_metadata")]
    [InlineData(ConversionJobKind.GeoJsonDxfDegreesV1, "gpkg", "dxf", "invalid_format_metadata")]
    public async Task Wrong_kind_or_formats_fail_before_any_input_is_opened(
        ConversionJobKind kind, string source, string target, string code)
    {
        var input = Bytes(Valid);
        var result = await Run(input, Claim(kind, source, target));
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, code), result);
        Assert.Equal(0, input.Opens);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(16L * 1024 * 1024 + 1)]
    public async Task Declared_size_outside_the_policy_fails_without_reading(long declared)
    {
        var read = false;
        var input = new Input(() => new ManagedJobInput(new ThrowingStream(() => read = true), declared));
        Assert.Equal("input_limit", (await Run(input)).FailureCode);
        Assert.False(read);
    }

    [Theory]
    [InlineData(5L)]
    [InlineData(5000L)]
    public async Task Stream_that_disagrees_with_the_declared_size_fails_permanently(long declared)
    {
        var result = await Run(Bytes(Valid, declared));
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, "input_size_mismatch"), result);
    }

    [Theory]
    [InlineData(true, ProcessingOutcome.RetryableFailure)]
    [InlineData(false, ProcessingOutcome.PermanentFailure)]
    public async Task Storage_failures_keep_their_retry_class(bool retryable, ProcessingOutcome outcome)
    {
        var input = new Input(() => throw new JobStorageException("input_ownership_lost", retryable));
        Assert.Equal(new ProcessingResult(outcome, "input_ownership_lost"), await Run(input));
    }

    [Fact]
    public async Task Io_and_permission_faults_are_retryable()
    {
        Assert.Equal(new ProcessingResult(ProcessingOutcome.RetryableFailure, "storage_io_uncertain"),
            await Run(new Input(() => throw new IOException("disk"))));
        Assert.Equal(new ProcessingResult(ProcessingOutcome.RetryableFailure, "storage_permission_denied"),
            await Run(new Input(() => throw new UnauthorizedAccessException())));
    }

    [Fact]
    public async Task Cancellation_propagates_and_is_not_converted_into_an_outcome()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Bytes(Valid), token: cancelled.Token));
    }

    [Fact]
    public async Task Cancellation_during_the_read_loop_propagates()
    {
        using var cancelled = new CancellationTokenSource();
        var input = new Input(() => new ManagedJobInput(new CancelOnRead(cancelled), 1024));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(input, token: cancelled.Token));
    }

    [Fact]
    public async Task Unexpected_validator_fault_is_a_deterministic_permanent_failure()
    {
        var faulty = new GeoJsonValidationService(new FaultyReader(), new NetTopologySuiteGeoJsonValidator());
        var result = await new GeoJsonDxfJobProcessor(Bytes(Valid), faulty).ProcessAsync(Claim(), default);
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, "invalid_geojson"), result);
    }

    [Fact]
    public async Task Router_sends_each_kind_to_its_processor_and_rejects_the_rest()
    {
        var manifest = new DevelopmentManifestProcessor(Bytes("x"), new NoOutput(), new DevelopmentManifestOptions());
        var router = new KindRoutedJobProcessor(manifest, new GeoJsonDxfJobProcessor(Bytes(Valid), Validation));

        var genuine = await router.ProcessAsync(Claim(), default);
        Assert.Equal("native_conversion_unavailable", genuine.FailureCode);

        var unknown = await router.ProcessAsync(Claim((ConversionJobKind)99), default);
        Assert.Equal(new ProcessingResult(ProcessingOutcome.PermanentFailure, "unsupported_job_kind"), unknown);
    }

    private sealed class NoOutput : IPrivateJobOutputStorage
    {
        public Task<PrivateJobOutput> PlaceAsync(JobOwnership owner, ReadOnlyMemory<byte> manifest, CancellationToken token) =>
            throw new InvalidOperationException("The test must not place output.");
        public void DiscardUnsubmitted(PrivateJobOutput output) { }
    }

    private sealed class ThrowingStream(Action touched) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) { touched(); return 0; }
        public override Task<int> ReadAsync(byte[] b, int o, int c, CancellationToken t) { touched(); return Task.FromResult(0); }
        public override ValueTask<int> ReadAsync(Memory<byte> m, CancellationToken t = default) { touched(); return ValueTask.FromResult(0); }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    private sealed class FaultyReader : IGeoJsonStructureReader
    {
        public Task<(System.Text.Json.JsonDocument Document, ValidationSummary Summary)> ReadAsync(Stream input, CancellationToken token) =>
            throw new InvalidOperationException("synthetic parser fault");
    }

    private sealed class CancelOnRead(CancellationTokenSource source) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => 1024;
        public override long Position { get => 0; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask<int> ReadAsync(Memory<byte> memory, CancellationToken token = default)
        {
            memory.Span[0] = (byte)'{';
            source.Cancel();
            return ValueTask.FromResult(1);
        }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
