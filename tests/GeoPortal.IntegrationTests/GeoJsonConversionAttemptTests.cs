using System.Text;
using System.Text.Json;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.IntegrationTests;

public sealed class GeoJsonConversionAttemptTests
{
    private const string Feature = """
        {"type":"Feature","geometry":{"type":"Point","coordinates":[1,2]},"properties":{"a":1}}
        """;

    [Fact]
    public async Task NormalisesBeforeExecutingAndRejectsConcurrentOrRepeatedUse()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(Feature));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fake = new FakeExecutor(async (input, output, token) =>
        {
            Assert.False(input.CanWrite);
            using var json = await JsonDocument.ParseAsync(input, cancellationToken: token);
            Assert.Equal("FeatureCollection", json.RootElement.GetProperty("type").GetString());
            Assert.Equal("""{"a":1}""",
                json.RootElement.GetProperty("features")[0].GetProperty("properties").GetProperty("properties_json").GetString());
            entered.SetResult();
            await release.Task.WaitAsync(token);
            await output.WriteAsync("fixture"u8.ToArray(), token);
            return ConversionExecutionOutcome.Succeeded;
        });
        var attempt = new GeoJsonConversionAttempt(new StructuralGeoJsonInputValidator(), fake);
        var running = attempt.RunAsync(source);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(new(ConversionAttemptOutcome.AlreadyStarted), await attempt.RunAsync(Stream.Null));
        }
        finally
        {
            release.TrySetResult();
        }

        Assert.Equal(new(ConversionAttemptOutcome.OutputObserved, OutputBytes: 7), await running);
        Assert.Equal(new(ConversionAttemptOutcome.AlreadyStarted), await attempt.RunAsync(Stream.Null));
        Assert.Equal(1, fake.Calls);
    }

    [Theory]
    [InlineData(false, "invalid_json")]
    [InlineData(true, "input_limit")]
    public async Task InvalidInputNeverReachesExecutor(bool oversized, string expectedCode)
    {
        using var source = new MemoryStream(oversized
            ? new byte[GeoJsonStructuralValidator.MaximumInputBytes + 1]
            : "{"u8.ToArray());
        var fake = new FakeExecutor((_, _, _) => throw new InvalidOperationException("Unexpected execution."));
        var attempt = new GeoJsonConversionAttempt(new StructuralGeoJsonInputValidator(), fake);

        Assert.Equal(new(ConversionAttemptOutcome.InvalidInput, expectedCode), await attempt.RunAsync(source));
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task AnExecutionFaultAfterWritingReturnsNoOutputAndCannotCompleteAgain()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(Feature));
        var fake = new FakeExecutor(async (_, output, token) =>
        {
            await output.WriteAsync("partial"u8.ToArray(), token);
            throw new IOException("Synthetic execution error.");
        });
        var attempt = new GeoJsonConversionAttempt(new StructuralGeoJsonInputValidator(), fake);

        Assert.Equal(new(ConversionAttemptOutcome.ExecutionFailed), await attempt.RunAsync(source));
        Assert.Equal(new(ConversionAttemptOutcome.AlreadyStarted), await attempt.RunAsync(Stream.Null));
        Assert.Equal(1, fake.Calls);
    }

    private sealed class FakeExecutor(Func<Stream, Stream, CancellationToken, Task<ConversionExecutionOutcome>> execute)
        : IGeoJsonConversionExecutor
    {
        public int Calls { get; private set; }

        public Task<ConversionExecutionOutcome> ExecuteAsync(Stream input, Stream output, CancellationToken token)
        {
            Calls++;
            return execute(input, output, token);
        }
    }
}
