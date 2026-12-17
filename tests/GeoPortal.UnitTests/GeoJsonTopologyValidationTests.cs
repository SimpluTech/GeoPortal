using System.Text;
using System.Text.Json;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.UnitTests;

public sealed class GeoJsonTopologyValidationTests
{
    [Theory]
    [InlineData("Point", "[1,2,30]")]
    [InlineData("MultiPoint", "[[1,2],[1,2,30]]")]
    [InlineData("LineString", "[[0,0],[2,2],[0,2],[2,0]]")]
    [InlineData("MultiLineString", "[[[0,0],[1,1]],[[1,0],[0,1]]]")]
    [InlineData("Polygon", "[[[0,0],[0,4],[4,4],[4,0],[0,0]]]")]
    [InlineData("Polygon", "[[[0,0],[4,0],[4,4],[0,4],[0,0]],[[1,1],[1,2],[2,2],[1,1]]]")]
    [InlineData("Polygon", "[[[0,0,10],[4,0,20],[4,4,30],[0,0,10]]]")]
    [InlineData("MultiPolygon", "[[[[0,0],[1,0],[1,1],[0,0]]],[[[1,1],[2,1],[2,2],[1,1]]]]")]
    [InlineData("MultiPolygon", "[]")]
    [InlineData("Point", "[]")]
    public async Task ValidatesInXYAndPreservesBytes(string kind, string coordinates)
    {
        var json = $$""" {"type":"{{kind}}","coordinates":{{coordinates}}} """;
        Assert.Equal(json, await ValidateAsync(json));
    }

    [Fact]
    public async Task AllowsMixedNullAndNestedCollectionGeometries()
    {
        const string json = """
            {"type":"FeatureCollection","features":[
              {"type":"Feature","properties":null,"geometry":null},
              {"type":"Feature","properties":{},"geometry":{"type":"Point","coordinates":[1,2]}},
              {"type":"Feature","properties":{},"geometry":{"type":"GeometryCollection","geometries":[
                {"type":"LineString","coordinates":[[0,0],[1,1]]},
                {"type":"GeometryCollection","geometries":[{"type":"GeometryCollection","geometries":[]}]}
              ]}}
            ]}
            """;
        Assert.Equal(json, await ValidateAsync(json));
        const string empty = """{"type":"FeatureCollection","features":[]}""";
        Assert.Equal(empty, await ValidateAsync(empty));
    }

    [Theory]
    [InlineData("Polygon", "[[[0,0],[4,4],[0,4],[4,0],[0,0]]]")]
    [InlineData("Polygon", "[[[0,0],[4,0],[4,4],[0,4],[0,0]],[[5,5],[6,5],[6,6],[5,5]]]")]
    [InlineData("Polygon", "[[[0,0],[8,0],[8,8],[0,8],[0,0]],[[1,1],[7,1],[7,7],[1,7],[1,1]],[[2,2],[3,2],[3,3],[2,2]]]")]
    [InlineData("MultiPolygon", "[[[[0,0],[4,0],[4,4],[0,4],[0,0]]],[[[2,2],[6,2],[6,6],[2,6],[2,2]]]]")]
    [InlineData("MultiPolygon", "[[[[0,0],[1,0],[1,1],[0,1],[0,0]]],[[[1,0],[2,0],[2,1],[1,1],[1,0]]]]")]
    [InlineData("LineString", "[[1,1,10],[1,1,20]]")]
    [InlineData("Polygon", "[[[1,1],[1,1],[1,1],[1,1]]]")]
    public async Task ClassifiesInvalidTopology(string kind, string coordinates)
    {
        var error = await Assert.ThrowsAsync<InvalidGeoJsonTopologyException>(
            () => ValidateAsync($$"""{"type":"{{kind}}","coordinates":{{coordinates}}}"""));
        Assert.Equal("invalid_topology", error.Code);
    }

    [Theory]
    [InlineData("""{"type":"Polygon","coordinates":[[[0,0],[1,0],[1,1],[2,2]]]}""", "invalid_ring")]
    [InlineData("""{"type":"Polygon","coordinates":[[]]}""", "empty_or_invalid_array")]
    [InlineData("""{"type":"MultiPoint","coordinates":[[]]}""", "empty_or_invalid_array")]
    [InlineData("""{"type":"CircularString","coordinates":[[0,0],[1,1]]}""", "unsupported_geometry")]
    [InlineData("""{"type":"GeometryCollection","geometries":[null]}""", "invalid_structure")]
    public async Task RejectsMalformedGeometryBeforeTopology(string json, string expected)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        using var output = new MemoryStream();
        var error = await Assert.ThrowsAsync<InvalidGeoJsonInputException>(() =>
            new TopologyGeoJsonInputValidator(new UnexpectedTopology()).ValidateAsync(input, output, default));
        Assert.Equal(expected, error.Code);
        Assert.Equal(0, output.Length);
    }

    [Fact]
    public async Task CapsPolygonTopologyWorkBeforeNtsValidation()
    {
        var positions = string.Join(",", Enumerable.Repeat("[0,0]", 2_002));
        var error = await Assert.ThrowsAsync<InvalidGeoJsonTopologyException>(
            () => ValidateAsync($$"""{"type":"Polygon","coordinates":[[{{positions}}]]}"""));
        Assert.Equal("topology_work_limit", error.Code);
    }

    [Fact]
    public async Task CapsEmptyGeometryComponentsWithoutReachingTopology()
    {
        var children = string.Join(",", Enumerable.Repeat("""{"type":"Point","coordinates":[]}""",
            GeoJsonStructuralValidator.MaximumTopologyComponents));
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(
            $$"""{"type":"GeometryCollection","geometries":[{{children}}]}"""));
        var error = await Assert.ThrowsAsync<InvalidGeoJsonInputException>(() =>
            new TopologyGeoJsonInputValidator(new UnexpectedTopology()).ValidateAsync(input, Stream.Null, default));
        Assert.Equal("geometry_component_limit", error.Code);
    }

    [Fact]
    public async Task NestedCollectionsStillHaveTheSharedJsonDepthLimit()
    {
        var json = """{"type":"Point","coordinates":[0,0]}""";
        for (var i = 0; i < GeoJsonStructuralValidator.MaximumJsonDepth; i++)
            json = $$"""{"type":"GeometryCollection","geometries":[{{json}}]}""";

        var error = await Assert.ThrowsAsync<InvalidGeoJsonInputException>(() => ValidateAsync(json));
        Assert.Equal("invalid_json", error.Code);
    }

    private static async Task<string> ValidateAsync(string json)
    {
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        using var output = new MemoryStream();
        await new TopologyGeoJsonInputValidator(new NetTopologySuiteGeoJsonValidator())
            .ValidateAsync(input, output, default);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private sealed class UnexpectedTopology : IGeoJsonTopologyValidator
    {
        public void Validate(JsonElement document, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Topology should not have been called.");
    }
}
