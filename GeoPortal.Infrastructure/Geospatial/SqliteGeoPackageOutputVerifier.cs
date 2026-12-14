using System.Buffers.Binary;
using System.Globalization;
using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

/// <summary>Verifies the standalone GeoPackage 1.2 XY vector subset.</summary>
public sealed class SqliteGeoPackageOutputVerifier : IGeoPackageOutputVerifier
{
    internal SyntheticFidelity? Fidelity { get; init; }

    private const int ApplicationId = 0x47504b47;
    private const int UserVersion = 10200;
    private const int MaximumTables = 32;
    private const int MaximumSchemaObjects = 128;
    private const int MaximumSrs = 128;
    private const int MaximumFeatures = 10_000;
    private static readonly string[] RequiredTables = ["gpkg_spatial_ref_sys", "gpkg_contents", "gpkg_geometry_columns"];

    public GeoPackageVerificationResult Verify(IStagedGeoPackage package, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (package is not PrivateGeoPackageStaging.StagedFile file)
            return new("invalid_staging_handle");

        try
        {
            CheckHeader(file.Path);
            using var db = new ReadOnlyGeoPackageSqlite(file.Path, cancellationToken);
            CheckSchema(db);
            var srs = SpatialReferences(db);
            var layers = Contents(db, srs);
            GeometryColumns(db, layers);

            Require(db.Query("PRAGMA integrity_check(1)").Select(row => row.Text(0, 512)).SequenceEqual(["ok"]),
                "sqlite_integrity_failed");
            Require(!db.Query("PRAGMA foreign_key_check").Any(), "sqlite_foreign_key_failed");

            var positions = 0;
            var components = 0;
            var features = 0;
            foreach (var (name, layer) in layers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var column = layer.Column ?? throw new GeoPackageRejection("invalid_geometry_metadata");
                CheckFeatureTable(db, name, column, layer.GeometryType);

                foreach (var row in db.Query($"SELECT {Quote(column)} FROM main.{Quote(name)}"))
                {
                    Require(++features <= MaximumFeatures, "feature_limit");
                    if (!row.IsNull(0))
                        GeoPackageGeometry.Validate(row.Blob(0, GeoPackageGeometry.MaximumBlobBytes), layer.GeometryType,
                            layer.Srs, ref positions, ref components, cancellationToken);
                }
            }
            Fidelity?.Compare(db, features, cancellationToken);
            return new(null, features);
        }
        catch (GeoPackageRejection error)
        {
            return new(error.Message);
        }
        catch (EndOfStreamException)
        {
            return new("invalid_sqlite");
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            return new("sqlite_unavailable");
        }
    }

    private static void CheckHeader(string path)
    {
        using var input = File.OpenRead(path);
        Require(input.Length <= PrivateGeoPackageStaging.MaximumFileBytes, "output_limit");
        Span<byte> header = stackalloc byte[100];
        input.ReadExactly(header);
        Require(header[..16].SequenceEqual("SQLite format 3\0"u8), "invalid_sqlite");
        var pageSize = (int)BinaryPrimitives.ReadUInt16BigEndian(header[16..]);
        pageSize = pageSize == 1 ? 65536 : pageSize;
        Require(pageSize >= 512 && (pageSize & (pageSize - 1)) == 0 && input.Length % pageSize == 0, "invalid_sqlite");
        Require(header[18] == 1 && header[19] == 1, "unsupported_sqlite_journal");
        if (header[24..28].SequenceEqual(header[92..96]))
            Require(BinaryPrimitives.ReadUInt32BigEndian(header[28..]) == input.Length / pageSize, "invalid_sqlite");
        Require(BinaryPrimitives.ReadInt32BigEndian(header[68..]) == ApplicationId, "invalid_application_id");
        Require(BinaryPrimitives.ReadInt32BigEndian(header[60..]) == UserVersion, "unsupported_user_version");
    }

    private static void CheckSchema(ReadOnlyGeoPackageSqlite db)
    {
        var objectCount = 0;
        var tables = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in db.Query("SELECT type, name, sql FROM main.sqlite_schema"))
        {
            Require(++objectCount <= MaximumSchemaObjects, "metadata_limit");
            var type = row.Text(0);
            var name = row.Text(1);
            if (type == "index" && row.IsNull(2))
                continue; // SQLite's implicit PRIMARY KEY/UNIQUE indexes.
            Require(type == "table" && row.Text(2, 16 * 1024).StartsWith("CREATE TABLE ", StringComparison.Ordinal),
                "unsupported_sqlite_schema");
            if (name == "sqlite_sequence")
                continue;
            Require(!name.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase) &&
                (!name.StartsWith("gpkg_", StringComparison.OrdinalIgnoreCase) || RequiredTables.Contains(name)),
                "unsupported_geopackage_schema");
            tables.Add(name);
            Require(tables.Count <= MaximumTables, "metadata_limit");
        }

        Require(RequiredTables.All(tables.Contains), "missing_metadata_table");
        foreach (var row in db.Query("PRAGMA main.table_list"))
        {
            Require(row.Text(2) is "table" or "view" && row.Integer(4) == 0, "unsupported_sqlite_schema");
        }
        foreach (var table in tables)
            foreach (var column in db.Query($"PRAGMA main.table_xinfo({Quote(table)})"))
                Require(column.Integer(6) == 0, "unsupported_sqlite_schema");
    }

    private static HashSet<int> SpatialReferences(ReadOnlyGeoPackageSqlite db)
    {
        var ids = new HashSet<int>();
        foreach (var row in db.Query("""
            SELECT srs_id, organization, organization_coordsys_id, srs_name, definition FROM main.gpkg_spatial_ref_sys
            """))
        {
            Require(ids.Count < MaximumSrs, "metadata_limit");
            var id = Int32(row.Integer(0));
            var organisation = row.Text(1);
            var organisationId = Int32(row.Integer(2));
            Require(ids.Add(id) && organisation.Length != 0 && row.Text(3).Length != 0 &&
                row.Text(4, 16 * 1024).Length != 0, "invalid_srs");
            if (id is -1 or 0 or 4326)
                Require(organisationId == id && organisation == (id == 4326 ? "EPSG" : "NONE"), "invalid_srs");
        }
        Require(ids.Contains(-1) && ids.Contains(0) && ids.Contains(4326), "invalid_srs");
        return ids;
    }

    private static Dictionary<string, Layer> Contents(ReadOnlyGeoPackageSqlite db, HashSet<int> srs)
    {
        var layers = new Dictionary<string, Layer>(StringComparer.Ordinal);
        var identifiers = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in db.Query("""
            SELECT table_name, data_type, srs_id, min_x, min_y, max_x, max_y, last_change, identifier, description FROM main.gpkg_contents
            """))
        {
            Require(layers.Count < MaximumTables - RequiredTables.Length, "metadata_limit");
            var table = row.Text(0);
            var srsId = Int32(row.Integer(2));
            Require(row.Text(1) == "features", "unsupported_contents_type");
            Require(table.Length != 0 && !table.StartsWith("gpkg_", StringComparison.OrdinalIgnoreCase) &&
                !table.StartsWith("sqlite_", StringComparison.OrdinalIgnoreCase) &&
                srs.Contains(srsId) && layers.TryAdd(table, new Layer(srsId)), "invalid_contents");

            Require(row.IsNull(8) || identifiers.Add(row.Text(8)), "invalid_contents");
            if (!row.IsNull(9))
                _ = row.Text(9, 16 * 1024);
            var changed = row.Text(7);
            Require(changed.EndsWith('Z') && DateTimeOffset.TryParseExact(changed,
                "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _),
                "invalid_contents");
            if (row.IsNull(3))
                Require(row.IsNull(4) && row.IsNull(5) && row.IsNull(6), "invalid_contents");
            else
            {
                var minX = row.Number(3);
                var minY = row.Number(4);
                var maxX = row.Number(5);
                var maxY = row.Number(6);
                Require(double.IsFinite(minX) && double.IsFinite(minY) && double.IsFinite(maxX) &&
                    double.IsFinite(maxY) && minX <= maxX && minY <= maxY, "invalid_contents");
            }
        }

        var actual = db.Query("SELECT name FROM main.sqlite_schema WHERE type='table'")
            .Select(row => row.Text(0)).Where(name => name != "sqlite_sequence" && !RequiredTables.Contains(name));
        Require(layers.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(actual), "invalid_contents");
        return layers;
    }

    private static void GeometryColumns(ReadOnlyGeoPackageSqlite db, Dictionary<string, Layer> layers)
    {
        foreach (var row in db.Query("""
            SELECT table_name, column_name, geometry_type_name, srs_id, z, m FROM main.gpkg_geometry_columns
            """))
        {
            var name = row.Text(0);
            var column = row.Text(1);
            var type = Array.IndexOf(GeoPackageGeometry.Types, row.Text(2));
            if (!layers.TryGetValue(name, out var layer) || layer.Column is not null || column.Length == 0 ||
                type < 0 || row.Integer(3) != layer.Srs || row.Integer(4) != 0 || row.Integer(5) != 0)
                throw new GeoPackageRejection("invalid_geometry_metadata");
            layers[name] = layer with { Column = column, GeometryType = type };
        }
    }

    private static void CheckFeatureTable(ReadOnlyGeoPackageSqlite db, string table, string geometryColumn, int type)
    {
        var geometryFound = false;
        var primaryKeyColumns = 0;
        foreach (var row in db.Query($"PRAGMA main.table_xinfo({Quote(table)})"))
        {
            var name = row.Text(1);
            var declaration = row.Text(2);
            if (row.Integer(5) != 0)
            {
                primaryKeyColumns++;
                Require(declaration.Equals("INTEGER", StringComparison.OrdinalIgnoreCase), "invalid_feature_table");
            }
            if (name == geometryColumn)
            {
                Require(declaration.Equals(GeoPackageGeometry.Types[type], StringComparison.OrdinalIgnoreCase),
                    "invalid_geometry_metadata");
                geometryFound = true;
            }
        }
        Require(geometryFound && primaryKeyColumns == 1 &&
            !db.Query($"PRAGMA main.index_list({Quote(table)})").Any(row => row.Text(3) == "pk"),
            "invalid_feature_table");
    }

    private static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static int Int32(long value) => value is >= int.MinValue and <= int.MaxValue
        ? (int)value : throw new GeoPackageRejection("invalid_metadata");

    private static void Require(bool condition, string code)
    {
        if (!condition)
            throw new GeoPackageRejection(code);
    }

    private sealed record Layer(int Srs, string? Column = null, int GeometryType = 0);
}
