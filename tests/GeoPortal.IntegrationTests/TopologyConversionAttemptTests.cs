using System.Text;
using System.Text.Json;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.IntegrationTests;

public sealed class TopologyConversionAttemptTests
{
    [Theory]
    [InlineData("""{"type":"Point","coordinates":[1,2,3]}""", ConversionAttemptOutcome.OutputObserved, null)]
    [InlineData("""{"type":"Polygon","coordinates":[[[0,0],[2,2],[0,2],[2,0],[0,0]]]}""",
        ConversionAttemptOutcome.TopologyRejected, "invalid_topology")]
    [InlineData("""{"type":"Polygon","coordinates":[[[0,0],[1,1]]]}""",
        ConversionAttemptOutcome.InvalidInput, "invalid_cardinality")]
    public async Task EnforcesGateOrder(string json, ConversionAttemptOutcome outcome, string? code)
    {
        var topology = new TopologyObserver();
        var fake = new Executor(json);
        var attempt = new GeoJsonConversionAttempt(new TopologyGeoJsonInputValidator(topology), fake);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));

        var result = await attempt.RunAsync(input);

        Assert.Equal(outcome, result.Outcome);
        Assert.Equal(code, result.ValidationCode);
        Assert.Equal(outcome == ConversionAttemptOutcome.InvalidInput ? 0 : 1, topology.Calls);
        Assert.Equal(outcome == ConversionAttemptOutcome.OutputObserved ? 1 : 0, fake.Calls);
        Assert.Equal(fake.Calls, result.OutputBytes);
        Assert.Equal(ConversionAttemptOutcome.AlreadyStarted, (await attempt.RunAsync(input)).Outcome);
    }

    [Fact]
    public async Task CancellationAtTopologyPreventsExecution()
    {
        using var cancellation = new CancellationTokenSource();
        var topology = new TopologyObserver(cancellation);
        var fake = new Executor("");
        var attempt = new GeoJsonConversionAttempt(new TopologyGeoJsonInputValidator(topology), fake);
        using var input = new MemoryStream("""{"type":"Point","coordinates":[1,2]}"""u8.ToArray());

        Assert.Equal(ConversionAttemptOutcome.Cancelled, (await attempt.RunAsync(input, cancellation.Token)).Outcome);
        Assert.Equal(1, topology.Calls);
        Assert.Equal(0, fake.Calls);
    }

    private sealed class TopologyObserver(CancellationTokenSource? cancellation = null) : IGeoJsonTopologyValidator
    {
        public int Calls { get; private set; }

        public void Validate(JsonElement document, CancellationToken token)
        {
            Calls++;
            cancellation?.Cancel();
            new NetTopologySuiteGeoJsonValidator().Validate(document, token);
        }
    }

    private sealed class Executor(string expected) : IGeoJsonConversionExecutor
    {
        public int Calls { get; private set; }

        public async Task<ConversionExecutionOutcome> ExecuteAsync(Stream input, Stream output, CancellationToken token)
        {
            Calls++;
            using var reader = new StreamReader(input, leaveOpen: true);
            Assert.Equal(expected, await reader.ReadToEndAsync(token));
            await output.WriteAsync("x"u8.ToArray(), token);
            return ConversionExecutionOutcome.Succeeded;
        }
    }
}
