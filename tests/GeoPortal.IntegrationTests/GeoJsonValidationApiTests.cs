using System.Net;
using System.Text;
using System.Text.Json;
using GeoPortal.Application.Geospatial;

namespace GeoPortal.IntegrationTests;

public sealed class GeoJsonValidationApiTests : IAsyncLifetime
{
    private const string Route = "/api/geojson/validate";
    private const string Point = """
        {"type":"Feature","properties":{"name":"private-data"},"geometry":{"type":"Point","coordinates":[12.34567,2]}}
        """;
    private const string Bow = """
        {"type":"Feature","properties":null,"geometry":{"type":"Polygon","coordinates":[[[0,0],[2,2],[0,2],[2,0],[0,0]]]}}
        """;
    // No database or Worker is available to this host.
    private readonly TestApplication _app = new("Host=127.0.0.1;Port=1;Database=unused", null);

    private HttpClient Client(bool local = true) => new(_app.Server.CreateHandler(context =>
        context.Connection.RemoteIpAddress = local ? IPAddress.Loopback : IPAddress.Parse("192.0.2.1")))
    {
        BaseAddress = new Uri("https://localhost")
    };

    [Theory]
    [InlineData(Point, 200, true, "structure_ok", "topology_ok")]
    [InlineData(Bow, 200, false, "structure_ok", "invalid_topology")]
    [InlineData("{", 400, false, "invalid_json", "structure_required")]
    [InlineData("{}", 200, false, "invalid_structure", "structure_required")]
    public async Task ReportIsSafeAndDownloadable(string json, int status, bool valid, string structure, string topology)
    {
        using var client = Client();
        using var response = await client.PostAsync(Route, new StringContent(json, Encoding.UTF8, "application/geo+json"));
        Assert.Equal(status, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var report = JsonSerializer.Deserialize<GeoJsonValidationReport>(bytes, JsonSerializerOptions.Web)!;
        Assert.Equal("1.0", report.SchemaVersion);
        Assert.Equal(valid, report.Valid);
        Assert.Equal(structure, report.Structure.Code);
        Assert.Equal(topology, report.Topology.Code);
        Assert.NotEmpty(report.Limitations);
        Assert.DoesNotContain("private-data", Encoding.UTF8.GetString(bytes));
        Assert.DoesNotContain("12.34567", Encoding.UTF8.GetString(bytes));
        Assert.Empty(Directory.EnumerateFileSystemEntries(_app.StorageRoot));
    }

    [Fact]
    public async Task CollectionSummarisesAllFeatures()
    {
        using var client = Client();
        var json = $"{{\"type\":\"FeatureCollection\",\"features\":[{Point},{Point}]}}";
        using var response = await client.PostAsync(Route, new StringContent(json, Encoding.UTF8, "application/geo+json"));
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal(2, doc.RootElement.GetProperty("summary").GetProperty("features").GetInt32());
    }

    [Theory]
    [InlineData(0, "application/geo+json", 400)]
    [InlineData(10, "text/plain", 415)]
    [InlineData(16777217, "application/geo+json", 413)]
    public async Task RequestErrorsReturnProblemDetails(int length, string type, int status)
    {
        using var client = Client();
        using var content = new ByteArrayContent(new byte[length]);
        content.Headers.ContentType = new(type);
        using var response = await client.PostAsync(Route, content);
        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task RejectsRemotePeer()
    {
        using var client = Client(false);
        using var response = await client.PostAsync(Route, new StringContent(Point, Encoding.UTF8, "application/geo+json"));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public Task InitializeAsync() => Task.CompletedTask;
    public Task DisposeAsync() => _app.DisposeAsync().AsTask();
}
