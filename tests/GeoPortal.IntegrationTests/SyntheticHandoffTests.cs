using System.Text;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;
using NetTopologySuite.IO;

namespace GeoPortal.IntegrationTests;

public sealed partial class GeoPackageVerificationTests
{
    private const string Attributes = """{"fid":true,"a'b":[null,1.00,{"x":"λ"}]}""";
    private const string PointInput = """
        {"type":"Feature","geometry":{"type":"Point","coordinates":[1,2]},"properties":null}
        """;
    private const string PointRows = "INSERT INTO features VALUES(1,X'" + Point + "','null',NULL);";

    private static string Schema(string type = "POINT") => Fixture + Layer
        .Replace(" AUTOINCREMENT", "").Replace("properties_json TEXT", "properties_json TEXT, source_id_json TEXT")
        .Replace("POINT", type);

    private sealed class FixtureExecutor(string expected, Action<Stream> write) : IGeoJsonConversionExecutor
    {
        public int Calls { get; private set; }

        public async Task<ConversionExecutionOutcome> ExecuteAsync(Stream input, Stream output, CancellationToken token)
        {
            Calls++;
            Assert.False(input.CanWrite);
            using var bytes = new MemoryStream();
            await input.CopyToAsync(bytes, token);
            Assert.Equal(Encoding.UTF8.GetBytes(expected), bytes.ToArray());
            write(output);
            return ConversionExecutionOutcome.Succeeded;
        }
    }

    private async Task<ConversionAttemptResult> Handoff(string json, Action<Stream> write,
        CancellationToken token = default)
    {
        Directory.CreateDirectory(Stage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var executor = new FixtureExecutor(json, write);
        var attempt = new SyntheticConversionHandoff(Stage, executor);
        using var input = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var result = await attempt.RunAsync(input, token);
        Assert.Equal(ConversionAttemptOutcome.AlreadyStarted, (await attempt.RunAsync(input)).Outcome);
        Assert.Equal(result.Outcome is ConversionAttemptOutcome.InvalidInput or ConversionAttemptOutcome.TopologyRejected
            ? 0 : 1, executor.Calls);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
        if (result.Outcome != ConversionAttemptOutcome.StagedVerified)
            Assert.Equal(0, result.OutputBytes);
        return result;
    }

    [Theory]
    [InlineData("Point", "[1,2]", "POINT (1 2)")]
    [InlineData("LineString", "[[1,2],[3,4]]", "LINESTRING (1 2,3 4)")]
    [InlineData("Polygon", "[[[0,0],[8,0],[8,8],[0,0]],[[4,1],[4,2],[5,1],[4,1]]]",
        "POLYGON ((0 0,8 0,8 8,0 0),(4 1,4 2,5 1,4 1))")]
    [InlineData("MultiPoint", "[[1,2],[3,4]]", "MULTIPOINT ((1 2),(3 4))")]
    [InlineData("MultiLineString", "[[[1,2],[3,4]],[[5,6],[7,8]]]", "MULTILINESTRING ((1 2,3 4),(5 6,7 8))")]
    [InlineData("MultiPolygon", "[[[[0,0],[8,0],[8,8],[0,0]]]]", "MULTIPOLYGON (((0 0,8 0,8 8,0 0)))")]
    public async Task SyntheticPreservesOrderedShapeAndJson(string kind, string coordinates, string wkt)
    {
        var json = "  " + $$$"""
            {"type":"Feature","id":"α","geometry":{"type":"{{{kind}}}","coordinates":{{{coordinates}}}},"properties":{{{Attributes}}}}
            """;
        var blob = "47500001E6100000" + Convert.ToHexString(new WKBWriter().Write(new WKTReader().Read(wkt)));
        var file = CreateDatabase(Schema(kind.ToUpperInvariant()) +
            $"INSERT INTO features VALUES(1,X'{blob}','{Attributes.Replace("'", "''")}','\"α\"');");
        var result = await Handoff(json, output => output.Write(File.ReadAllBytes(file)));
        Assert.True(result.Outcome == ConversionAttemptOutcome.StagedVerified, result.ToString());
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("DELETE FROM features WHERE fid=2", "feature_count_mismatch")]
    [InlineData("INSERT INTO features SELECT 3,geom,properties_json,source_id_json FROM features WHERE fid=1", "feature_count_mismatch")]
    [InlineData("UPDATE features SET fid=3 WHERE fid=2", "feature_identity_mismatch")]
    [InlineData("UPDATE features SET properties_json='null',source_id_json=NULL WHERE fid=2", "attribute_mismatch")]
    [InlineData("UPDATE features SET properties_json=NULL WHERE fid=1", "attribute_mismatch")]
    [InlineData("UPDATE features SET properties_json='{}' WHERE fid=2", "attribute_mismatch")]
    [InlineData("UPDATE features SET properties_json='{\"n\":\"2\"}' WHERE fid=2", "attribute_mismatch")]
    [InlineData("UPDATE features SET properties_json='{\"n\":3}' WHERE fid=2", "attribute_mismatch")]
    [InlineData("UPDATE features SET source_id_json='\"7\"' WHERE fid=2", "attribute_mismatch")]
    [InlineData("UPDATE features SET geom=NULL", "geometry_mismatch")]
    [InlineData("UPDATE features SET geom=X'47500001E61000000101000000010000000000F03F0000000000000040'", "geometry_mismatch")]
    [InlineData("UPDATE gpkg_spatial_ref_sys SET definition='wrong' WHERE srs_id=4326", "layer_mismatch")]
    [InlineData("UPDATE gpkg_contents SET min_x=0,min_y=0,max_x=0,max_y=0", "layer_mismatch")]
    [InlineData("ALTER TABLE features ADD COLUMN extra TEXT", "schema_mismatch")]
    [InlineData("ALTER TABLE features DROP COLUMN source_id_json", "schema_mismatch")]
    [InlineData("CREATE TABLE other(fid INTEGER PRIMARY KEY,geom POINT); INSERT INTO gpkg_contents SELECT 'other',data_type,'other','',last_change,NULL,NULL,NULL,NULL,4326 FROM gpkg_contents; INSERT INTO gpkg_geometry_columns VALUES('other','geom','POINT',4326,0,0)", "layer_mismatch")]
    public async Task SyntheticChecksStructurallyValidRows(string mutation, string? failure)
    {
        var second = PointInput.Replace("\"properties\":null", "\"id\":7,\"properties\":{\"n\":2}");
        var json = $"{{\"type\":\"FeatureCollection\",\"features\":[{PointInput},{second}]}}";
        var file = CreateDatabase(Schema() + PointRows +
            $"INSERT INTO features VALUES(2,X'{Point}','{{\"n\":2}}','7');" + mutation);
        var result = await Handoff(json, output => output.Write(File.ReadAllBytes(file)));
        Assert.Equal(failure, result.ValidationCode);
        Assert.Equal(failure == null ? ConversionAttemptOutcome.StagedVerified :
            ConversionAttemptOutcome.VerificationFailed, result.Outcome);
    }

    [Theory]
    [InlineData("LineString", "[[1,2],[3,4]]", "LINESTRING (3 4,1 2)")]
    [InlineData("Polygon", "[[[0,0],[8,0],[8,8],[0,0]],[[4,1],[4,2],[5,1],[4,1]]]", "POLYGON ((0 0,8 0,8 8,0 0))")]
    [InlineData("Polygon", "[[[0,0],[8,0],[8,8],[0,0]]]", "POLYGON ((0 0,8 8,8 0,0 0))")]
    [InlineData("Point", "[1,2]", "MULTIPOINT ((1 2))")]
    public async Task SyntheticRejectsChangedShape(string kind, string coordinates, string wkt)
    {
        var json = PointInput.Replace("Point", kind).Replace("[1,2]", coordinates);
        var shape = new WKTReader().Read(wkt);
        var blob = "47500001E6100000" + Convert.ToHexString(new WKBWriter().Write(shape));
        var file = CreateDatabase(Schema(shape.GeometryType.ToUpperInvariant()) + PointRows.Replace(Point, blob));
        var result = await Handoff(json, output => output.Write(File.ReadAllBytes(file)));
        Assert.Equal(ConversionAttemptOutcome.VerificationFailed, result.Outcome);
    }

    [Fact]
    public async Task SyntheticRejectsBeforeExecution()
    {
        var line = PointInput.Replace("Point", "LineString").Replace("[1,2]", "[[1,2],[3,4]]");
        string[] invalid = [
            PointInput.Replace("[1,2]", "[1,2,3]"),
            PointInput.Replace("Point", "GeometryCollection").Replace("\"coordinates\":[1,2]", "\"geometries\":[]"),
            PointInput.Replace("null", "true"),
            $"{{\"type\":\"FeatureCollection\",\"features\":[{PointInput},{line}]}}"
        ];
        foreach (var json in invalid)
            Assert.Equal(ConversionAttemptOutcome.InvalidInput, (await Handoff(json, _ => Assert.Fail())).Outcome);
        var bow = PointInput.Replace("Point", "Polygon").Replace("[1,2]", "[[[0,0],[2,2],[0,2],[2,0],[0,0]]]");
        Assert.Equal(ConversionAttemptOutcome.TopologyRejected, (await Handoff(bow, _ => Assert.Fail())).Outcome);
    }

    [Fact]
    public async Task SyntheticHonoursComponentBudgetBeforeTopology()
    {
        var parts = string.Join(',', Enumerable.Repeat("[1,2]", GeoJsonStructuralValidator.MaximumPositions));
        var input = PointInput.Replace("Point", "MultiPoint").Replace("[1,2]", $"[{parts}]");
        var result = await Handoff(input, _ => Assert.Fail());
        Assert.Equal("geometry_component_limit", result.ValidationCode);
    }

    [Fact]
    public async Task SyntheticCancellationInsideVerifierCleansPrivateFile()
    {
        Directory.CreateDirectory(Stage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        using var stop = new CancellationTokenSource();
        var staging = new PrivateGeoPackageStaging(Stage, new CancellingVerifier(stop));
        await using var source = File.OpenRead(CreateDatabase(Schema() + PointRows));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => staging.StageAndVerifyAsync(source, stop.Token));
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
    }

    private sealed class CancellingVerifier(CancellationTokenSource stop) : IGeoPackageOutputVerifier
    {
        public GeoPackageVerificationResult Verify(IStagedGeoPackage package, CancellationToken token)
        {
            stop.Cancel();
            return new SqliteGeoPackageOutputVerifier().Verify(package, token);
        }
    }

    [Fact]
    public async Task SyntheticDiscardsInvalidCancelledAndOversizedWrites()
    {
        var bytes = File.ReadAllBytes(CreateDatabase(Schema() + PointRows));
        foreach (var bad in new[] { new byte[512], bytes[..^1] })
            Assert.Equal(ConversionAttemptOutcome.VerificationFailed,
                (await Handoff(PointInput, output => output.Write(bad))).Outcome);
        using var stop = new CancellationTokenSource();
        Assert.Equal(ConversionAttemptOutcome.Cancelled, (await Handoff(PointInput, output =>
        {
            output.Write(bytes);
            stop.Cancel();
        }, stop.Token)).Outcome);
        Assert.Equal(ConversionAttemptOutcome.OutputLimitExceeded, (await Handoff(PointInput, output =>
        {
            var chunk = new byte[1024 * 1024];
            for (var i = 0; i < 64; i++)
                output.Write(chunk);
            output.WriteByte(1);
        })).Outcome);
    }
}
