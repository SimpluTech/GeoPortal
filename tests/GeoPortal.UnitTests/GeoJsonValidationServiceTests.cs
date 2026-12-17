using System.Text;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.UnitTests;

public sealed class GeoJsonValidationServiceTests
{
    private static readonly GeoJsonValidationService Service = new(new GeoJsonStructureReader(),
        new NetTopologySuiteGeoJsonValidator());

    private static async Task<GeoJsonValidationReport> Check(string kind, string coordinates)
    {
        var json = $$$"""
            {"type":"Feature","geometry":{"type":"{{{kind}}}","coordinates":{{{coordinates}}}},"properties":null}
            """;
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return await Service.ValidateAsync(stream, default);
    }

    [Theory]
    [InlineData("Point", "[1,2]", 1)]
    [InlineData("LineString", "[[1,2],[3,4]]", 2)]
    [InlineData("Polygon", "[[[0,0],[3,0],[3,3],[0,0]]]", 4)]
    [InlineData("MultiPoint", "[[1,2],[3,4]]", 2)]
    [InlineData("MultiLineString", "[[[1,2],[3,4]]]", 2)]
    [InlineData("MultiPolygon", "[[[[0,0],[3,0],[3,3],[0,0]]]]", 4)]
    public async Task ReportsSupportedGeometry(string kind, string coordinates, int positions)
    {
        var report = await Check(kind, coordinates);
        Assert.True(report.Valid);
        Assert.Equal(new ValidationSummary(kind, 1, positions), report.Summary);
        Assert.Equal("passed", report.Topology.Status);
    }

    [Theory]
    [InlineData("Point", "[1,2,3]", "invalid_position")]
    [InlineData("Point", "[1,91]", "invalid_coordinate")]
    [InlineData("Circle", "[1,2]", "unsupported_geometry")]
    public async Task SkipsTopologyOnStructuralFailure(string kind, string coordinates, string code)
    {
        var report = await Check(kind, coordinates);
        Assert.False(report.Valid);
        Assert.Equal(code, report.Structure.Code);
        Assert.Equal("skipped", report.Topology.Status);
        Assert.Null(report.Summary);
    }

    [Fact]
    public async Task CancellationDoesNotReturnAReport()
    {
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Service.ValidateAsync(Stream.Null, new CancellationToken(true)));
    }

    [Fact]
    public async Task RejectsStreamOverLimitWithoutContentLength()
    {
        using var input = new MemoryStream(new byte[GeoJsonValidationService.MaximumBytes + 1]);
        var error = await Assert.ThrowsAsync<InvalidGeoJsonInputException>(() => Service.ValidateAsync(input, default));
        Assert.Equal("input_limit", error.Code);
    }
}
