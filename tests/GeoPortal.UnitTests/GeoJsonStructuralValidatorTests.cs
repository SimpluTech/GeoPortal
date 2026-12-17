using System.Text;
using System.Text.Json;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.UnitTests;

public sealed class GeoJsonStructuralValidatorTests
{
    [Theory]
    [InlineData("Point", "[180,-90]", 1)]
    [InlineData("LineString", "[[0,0],[1,1]]", 2)]
    [InlineData("Polygon", "[[[0,0],[1,0],[0,1],[0,0]]]", 4)]
    [InlineData("MultiPoint", "[[0,0],[1,1]]", 2)]
    [InlineData("MultiLineString", "[[[0,0],[1,1]]]", 2)]
    [InlineData("MultiPolygon", "[[[[0,0],[1,0],[0,1],[0,0]]]]", 4)]
    public async Task Valid_geometry_and_exact_attributes_are_normalised(string geometry, string coordinates, int count)
    {
        const string properties = """{"fid":9007199254740993,"stuff":[true,null,{"crs":"property","number":1.234567890123456789e+42}]}""";
        var (summary, output) = await Validate(Feature(geometry, coordinates, properties, "9007199254740993"));
        Assert.Equal(new GeoJsonStructuralSummary(geometry, 1, count), summary);
        using var json = JsonDocument.Parse(output);
        Assert.Equal("FeatureCollection", json.RootElement.GetProperty("type").GetString());
        var feature = json.RootElement.GetProperty("features")[0];
        Assert.Equal(coordinates, feature.GetProperty("geometry").GetProperty("coordinates").GetRawText());
        var values = feature.GetProperty("properties");
        Assert.Equal(properties, values.GetProperty("properties_json").GetString());
        Assert.Equal("9007199254740993", values.GetProperty("source_id_json").GetString());
        Assert.False(values.TryGetProperty("fid", out _));
        Assert.Equal(output, (await Validate(Feature(geometry, coordinates, properties, "9007199254740993"))).Output);
    }

    [Theory]
    [InlineData("[1.8e2,9.0e1]")]
    [InlineData("[-180.0000,-9e1]")]
    [InlineData("[179.99999999999999999999999999999,0]")]
    public async Task Exact_decimal_coordinate_bounds_accept_inside_and_at_boundary(string coordinates) =>
        Assert.Equal(1, (await Validate(Feature("Point", coordinates))).Summary.Positions);

    [Theory]
    [InlineData("[180.00000000000000000001,0]", "invalid_coordinate")]
    [InlineData("[0,-90.00000000000000000001]", "invalid_coordinate")]
    [InlineData("[0,-1e9999]", "invalid_coordinate")]
    [InlineData("[0,\"1\"]", "invalid_coordinate")]
    [InlineData("[0,0,0]", "invalid_position")]
    [InlineData("[0]", "invalid_position")]
    [InlineData("[]", "empty_or_invalid_array")]
    public async Task Invalid_points_are_rejected(string coordinates, string code) =>
        await Reject(Feature("Point", coordinates), code);

    [Fact]
    public async Task Collection_accepts_homogeneous_features_and_optional_ids()
    {
        var (summary, output) = await Validate(Collection([Feature(properties: "null"), Feature(id: "\"suffix\"")]));
        Assert.Equal(new GeoJsonStructuralSummary("Point", 2, 2), summary);
        using var json = JsonDocument.Parse(output);
        var features = json.RootElement.GetProperty("features");
        Assert.False(features[0].GetProperty("properties").TryGetProperty("source_id_json", out _));
        Assert.Equal("null", features[0].GetProperty("properties").GetProperty("properties_json").GetString());
        Assert.Equal("\"suffix\"", features[1].GetProperty("properties").GetProperty("source_id_json").GetString());
    }

    [Theory]
    [InlineData("{", "invalid_json")]
    [InlineData("{} {}", "invalid_json")]
    [InlineData("{\"type\":\"Point\",\"coordinates\":[0,0]}", "unsupported_root")]
    [InlineData("{\"type\":\"FeatureCollection\",\"features\":[]}", "empty_or_invalid_array")]
    [InlineData("{\"type\":\"Feature\",\"geometry\":null,\"properties\":null}", "invalid_feature")]
    [InlineData("{\"type\":\"FeatureCollection\",\"crs\":null,\"features\":[]}", "unsupported_crs")]
    [InlineData("{\"type\":\"FeatureCollection\",\"features\":[{\"type\":\"FeatureCollection\",\"features\":[]}]}", "invalid_feature")]
    public async Task Invalid_roots_are_rejected(string json, string code) => await Reject(json, code);

    [Fact]
    public async Task Duplicates_mixed_types_and_invalid_rings_are_rejected()
    {
        await Reject(Feature(properties: """{"nested":{"x":1,"\u0078":2}}"""), "duplicate_member");
        await Reject(Feature(properties: "[]"), "invalid_properties");
        await Reject(Feature(id: "true"), "invalid_id");
        await Reject(Collection([Feature(), Feature("LineString", "[[0,0],[1,1]]")]), "mixed_geometry");
        await Reject(Feature("Polygon", "[[[0,0],[1,0],[0,1],[0,2]]]"), "invalid_ring");
        await Reject(Feature("Polygon", "[[[0,0],[1,0],[1,0],[0,0]]]"), "invalid_ring");
        await Reject(Feature("Polygon", "[[[0,0],[1,0],[0,0]]]"), "invalid_cardinality");
        await Reject(Feature("LineString", "[[179,0],[-179,0]]"), "antimeridian_segment");
        await Reject(Feature("GeometryCollection", "[]"), "unsupported_geometry");
    }

    [Fact]
    public async Task Property_and_depth_limits_are_inclusive()
    {
        const string prefix = "{\"x\":\"";
        const string suffix = "\"}";
        string Property(int bytes) => prefix + new string('x', bytes - prefix.Length - suffix.Length) + suffix;
        Assert.Equal(1, (await Validate(Feature(properties: Property(64 * 1024)))).Summary.Features);
        await Reject(Feature(properties: Property(64 * 1024 + 1)), "property_limit");
        string Depth(int n) => "{\"x\":" + new string('[', n) + "0" + new string(']', n) + "}";
        await Validate(Feature(properties: Depth(30)));
        await Reject(Feature(properties: Depth(31)), "invalid_json");
    }

    [Fact]
    public async Task Input_feature_and_position_limits_are_inclusive()
    {
        var feature = Feature();
        await Validate(feature.PadRight(16 * 1024 * 1024));
        await Reject(feature.PadRight(16 * 1024 * 1024 + 1), "input_limit");
        Assert.Equal(10_000, (await Validate(Collection(Enumerable.Repeat(feature, 10_000)))).Summary.Features);
        await Reject(Collection(Enumerable.Repeat(feature, 10_001)), "feature_limit");
        string Line(int n) => Feature("LineString", "[" + string.Concat(Enumerable.Repeat("[0,0],", n - 1)) + "[1,1]]");
        Assert.Equal(250_000, (await Validate(Line(250_000))).Summary.Positions);
        await Reject(Line(250_001), "position_limit");
    }

    [Fact]
    public async Task Cancelled_input_and_invalid_utf8_do_not_write_output()
    {
        using var output = new MemoryStream();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GeoJsonStructuralValidator.ValidateAndNormaliseAsync(new MemoryStream(Encoding.UTF8.GetBytes(Feature())), output, cancelled.Token));
        using var invalid = new MemoryStream([0x7b, 0xff, 0x7d]);
        Assert.Equal("invalid_json", (await Assert.ThrowsAsync<GeoJsonValidationException>(() =>
            GeoJsonStructuralValidator.ValidateAndNormaliseAsync(invalid, output))).Code);
        Assert.Empty(output.ToArray());
    }

    [Fact]
    public async Task Cancellation_after_validation_does_not_flush_partial_output_synchronously()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(Feature()));
        using var cancelled = new CancellationTokenSource();
        using var output = new CancelOnWriteStream(cancelled);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            GeoJsonStructuralValidator.ValidateAndNormaliseAsync(source, output, cancelled.Token));
        Assert.Empty(output.ToArray());
    }

    [Fact]
    public async Task Ring_with_self_intersection_receives_only_a_structural_summary()
    {
        var result = await Validate(Feature("Polygon", "[[[0,0],[1,1],[0,1],[1,0],[0,0]]]"));
        Assert.Equal(new GeoJsonStructuralSummary("Polygon", 1, 5), result.Summary);
    }

    private sealed class CancelOnWriteStream(CancellationTokenSource cancellation) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) =>
            throw new InvalidOperationException("Output must use cancellable writes.");

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            return ValueTask.FromCanceled(cancellationToken);
        }
    }

    private static string Feature(string geometry = "Point", string coordinates = "[0,0]", string properties = "{}", string? id = null) =>
        $$"""{"type":"Feature","geometry":{"type":"{{geometry}}","coordinates":{{coordinates}}},"properties":{{properties}}{{(id is null ? "" : ",\"id\":" + id)}}}""";

    private static string Collection(IEnumerable<string> features) =>
        "{\"type\":\"FeatureCollection\",\"features\":[" + string.Join(',', features) + "]}";

    private static async Task<(GeoJsonStructuralSummary Summary, string Output)> Validate(string text)
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(text));
        using var output = new MemoryStream();
        var summary = await GeoJsonStructuralValidator.ValidateAndNormaliseAsync(source, output);
        return (summary, Encoding.UTF8.GetString(output.ToArray()));
    }

    private static async Task Reject(string text, string code)
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes(text));
        using var output = new MemoryStream();
        var error = await Assert.ThrowsAsync<GeoJsonValidationException>(() =>
            GeoJsonStructuralValidator.ValidateAndNormaliseAsync(source, output));
        Assert.Equal(code, error.Code);
        Assert.Empty(output.ToArray());
    }
}
