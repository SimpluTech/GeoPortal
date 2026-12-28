using System.Text.Json;
using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

/// <summary>One standalone attempt with a trusted fixture executor and dedicated private directory.</summary>
public sealed class SyntheticConversionHandoff(string directory, IGeoJsonConversionExecutor executor)
{
    private int _started;

    public async Task<ConversionAttemptResult> RunAsync(Stream input, CancellationToken token = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            return new(ConversionAttemptOutcome.AlreadyStarted);

        using var fidelity = new SyntheticFidelity();
        var verifier = new SqliteGeoPackageOutputVerifier { Fidelity = fidelity };
        var staging = new PrivateGeoPackageStaging(directory, verifier);
        return await new GeoJsonConversionAttempt(fidelity, executor).RunStagedAsync(input, staging, token);
    }
}

// The accepted document stays private and alive until staging has finished.
internal sealed class SyntheticFidelity : IGeoJsonInputValidator, IDisposable
{
    private JsonDocument? _document;

    public async Task ValidateAsync(Stream input, Stream interchange, CancellationToken cancellationToken)
    {
        try
        {
            _document = await GeoJsonStructuralValidator.ValidateConversionAsync(input, interchange, cancellationToken);
        }
        catch (GeoJsonValidationException error)
        {
            throw new InvalidGeoJsonInputException(error.Code);
        }
    }

    internal void Compare(ReadOnlyGeoPackageSqlite db, int count, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var root = _document!.RootElement;
        JsonElement[] features = root.GetProperty("type").GetString() == "Feature"
            ? [root] : root.GetProperty("features").EnumerateArray().ToArray();
        if (features.Length != count)
            throw new GeoPackageRejection("feature_count_mismatch");

        var kind = features[0].GetProperty("geometry").GetProperty("type").GetString()!.ToUpperInvariant();
        CheckLayer(db, kind);

        var index = 0;
        var positions = 0;
        var components = 0;
        var type = Array.IndexOf(GeoPackageGeometry.Types, kind);
        foreach (var row in db.Query("SELECT fid, geom, properties_json, source_id_json FROM main.features ORDER BY fid"))
        {
            token.ThrowIfCancellationRequested();
            if (index >= count || row.Integer(0) != index + 1)
                throw new GeoPackageRejection("feature_identity_mismatch");
            var feature = features[index++];
            const int limit = GeoJsonStructuralValidator.MaximumPropertyBytes;
            if (row.IsNull(2) || row.Text(2, limit) != feature.GetProperty("properties").GetRawText() ||
                (feature.TryGetProperty("id", out var id)
                    ? row.IsNull(3) || row.Text(3, limit) != id.GetRawText()
                    : !row.IsNull(3)))
                throw new GeoPackageRejection("attribute_mismatch");

            if (row.IsNull(1))
                throw new GeoPackageRejection("geometry_mismatch");
            var actual = GeoPackageGeometry.Validate(row.Blob(1, GeoPackageGeometry.MaximumBlobBytes),
                type, 4326, ref positions, ref components, token);
            var expected = NetTopologySuiteGeoJsonValidator.ReadShape(feature.GetProperty("geometry"), token);
            if (!expected.EqualsExact(actual, 0))
                throw new GeoPackageRejection("geometry_mismatch");
        }
        if (index != count)
            throw new GeoPackageRejection("feature_count_mismatch");
    }

    private static void CheckLayer(ReadOnlyGeoPackageSqlite db, string kind)
    {
        const string definition = """
            GEOGCS["WGS 84",DATUM["WGS_1984",SPHEROID["WGS 84",6378137,298.257223563]],PRIMEM["Greenwich",0],UNIT["degree",0.0174532925199433]]
            """;
        var layers = db.Query("SELECT table_name,column_name,geometry_type_name,srs_id FROM main.gpkg_geometry_columns")
            .Select(row => (row.Text(0), row.Text(1), row.Text(2), row.Integer(3)));
        if (!layers.SequenceEqual([("features", "geom", kind, 4326L)]) ||
            !db.Query("SELECT srs_name, definition FROM main.gpkg_spatial_ref_sys WHERE srs_id=4326")
                .Select(row => (row.Text(0), row.Text(1))).SequenceEqual([("WGS 84", definition)]) ||
            db.Query("SELECT min_x FROM main.gpkg_contents").Any(row => !row.IsNull(0)))
            throw new GeoPackageRejection("layer_mismatch");

        // Pin the synthetic table declaration, including constraints and column order.
        var schema = $"CREATE TABLE features(fid INTEGER PRIMARY KEY, geom {kind}, properties_json TEXT, source_id_json TEXT)";
        if (!db.Query("SELECT sql FROM main.sqlite_schema WHERE name='features'")
            .Select(row => row.Text(0)).SequenceEqual([schema]))
            throw new GeoPackageRejection("schema_mismatch");
    }

    public void Dispose() => _document?.Dispose();
}
