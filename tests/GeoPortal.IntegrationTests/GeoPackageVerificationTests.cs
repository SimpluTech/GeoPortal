using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using GeoPortal.Infrastructure.Geospatial;

namespace GeoPortal.IntegrationTests;

[SupportedOSPlatform("linux")]
public sealed partial class GeoPackageVerificationTests : IDisposable
{
    private readonly DirectoryInfo _workspace = Directory.CreateTempSubdirectory("geoportal-gpkg-");
    private string Stage => Path.Combine(_workspace.FullName, "stage");

    private const string Point = "47500001E61000000101000000000000000000F03F0000000000000040";
    private const string EmptyPoint = "47500011E61000000101000000000000000000F87F000000000000F87F";
    private const string Fixture = """
        PRAGMA application_id = 1196444487;
        PRAGMA user_version = 10200;
        CREATE TABLE gpkg_spatial_ref_sys (
            srs_name TEXT NOT NULL, srs_id INTEGER PRIMARY KEY, organization TEXT NOT NULL,
            organization_coordsys_id INTEGER NOT NULL, definition TEXT NOT NULL, description TEXT);
        INSERT INTO gpkg_spatial_ref_sys VALUES
            ('Undefined Cartesian',-1,'NONE',-1,'undefined',NULL),
            ('Undefined Geographic',0,'NONE',0,'undefined',NULL),
            ('WGS 84',4326,'EPSG',4326,'GEOGCS["WGS 84",DATUM["WGS_1984",SPHEROID["WGS 84",6378137,298.257223563]],PRIMEM["Greenwich",0],UNIT["degree",0.0174532925199433]]',NULL);
        CREATE TABLE gpkg_contents (
            table_name TEXT PRIMARY KEY, data_type TEXT NOT NULL, identifier TEXT UNIQUE, description TEXT,
            last_change DATETIME NOT NULL, min_x DOUBLE, min_y DOUBLE, max_x DOUBLE, max_y DOUBLE,
            srs_id INTEGER REFERENCES gpkg_spatial_ref_sys(srs_id));
        CREATE TABLE gpkg_geometry_columns (
            table_name TEXT NOT NULL REFERENCES gpkg_contents(table_name), column_name TEXT NOT NULL,
            geometry_type_name TEXT NOT NULL, srs_id INTEGER NOT NULL REFERENCES gpkg_spatial_ref_sys(srs_id),
            z TINYINT NOT NULL, m TINYINT NOT NULL, PRIMARY KEY(table_name,column_name), UNIQUE(table_name));
        """;
    private const string Layer = """
        CREATE TABLE features(fid INTEGER PRIMARY KEY AUTOINCREMENT, geom POINT, properties_json TEXT);
        INSERT INTO gpkg_contents VALUES ('features','features','features','','2026-12-12T00:00:00.000Z',NULL,NULL,NULL,NULL,4326);
        INSERT INTO gpkg_geometry_columns VALUES ('features','geom','POINT',4326,0,0);
        """;

    [Theory]
    [InlineData("", 0)]
    [InlineData(Layer, 0)]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES (X'" + Point + "');", 1)]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES (X'" + Point + "'), (NULL), (X'" + EmptyPoint + "');", 3)]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES (X'47500002000010E63FF00000000000003FF00000000000004000000000000000400000000000000000000000013FF00000000000004000000000000000');", 1)]
    public async Task AcceptsValidStandaloneVectorPackages(string sql, int features)
    {
        var result = await VerifyAsync(Fixture + sql);
        Assert.True(result.Verified, result.FailureCode);
        Assert.Equal(features, result.FeatureCount);
    }

    [Theory]
    [InlineData("LINESTRING", "LINESTRING (0 0, 1 1)")]
    [InlineData("POLYGON", "POLYGON ((0 0, 0 4, 4 4, 4 0, 0 0), (1 1, 2 1, 2 2, 1 1))")]
    [InlineData("MULTIPOINT", "MULTIPOINT ((0 0), (1 1))")]
    [InlineData("MULTILINESTRING", "MULTILINESTRING ((0 0, 1 1), (2 2, 3 3))")]
    [InlineData("MULTIPOLYGON", "MULTIPOLYGON (((0 0, 1 1, 1 0, 0 0)))")]
    [InlineData("GEOMETRYCOLLECTION", "GEOMETRYCOLLECTION (POINT (1 1), GEOMETRYCOLLECTION (LINESTRING (0 0, 1 1)))")]
    public async Task DecodesCoreWkbTypes(string type, string wkt)
    {
        var wkb = new NetTopologySuite.IO.WKBWriter().Write(new NetTopologySuite.IO.WKTReader().Read(wkt));
        var sql = Fixture + Layer.Replace("POINT", type, StringComparison.Ordinal) +
            $"INSERT INTO features(geom) VALUES (X'47500001E6100000{Convert.ToHexString(wkb)}');";
        var result = await VerifyAsync(sql);
        Assert.True(result.Verified, result.FailureCode);
        Assert.Equal(1, result.FeatureCount);
    }

    [Theory]
    [InlineData("DROP TABLE gpkg_geometry_columns;", "missing_metadata_table")]
    [InlineData("PRAGMA application_id=0;", "invalid_application_id")]
    [InlineData("PRAGMA user_version=10300;", "unsupported_user_version")]
    [InlineData("DELETE FROM gpkg_spatial_ref_sys WHERE srs_id=4326;", "invalid_srs")]
    [InlineData(Layer + "UPDATE gpkg_contents SET min_x=10,min_y=0,max_x=5,max_y=1;", "invalid_contents")]
    [InlineData(Layer + "UPDATE gpkg_geometry_columns SET srs_id=0;", "invalid_geometry_metadata")]
    [InlineData(Layer + "UPDATE gpkg_geometry_columns SET z=1;", "invalid_geometry_metadata")]
    [InlineData(Layer + "UPDATE gpkg_geometry_columns SET column_name='absent';", "invalid_feature_table")]
    [InlineData(Layer + "UPDATE gpkg_geometry_columns SET geometry_type_name='POLYGON';", "invalid_geometry_metadata")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'475000');", "invalid_geometry_header")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'47500021E6100000');", "invalid_geometry_header")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'47500001E61000000101000000');", "invalid_geometry_blob")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'" + Point + "00');", "invalid_geometry_blob")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES('not a blob');", "invalid_geometry_blob")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(zeroblob(524289));", "geometry_work_limit")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'47500001E610000001E9030000');", "invalid_geometry_blob")]
    [InlineData(Layer + "INSERT INTO features(geom) VALUES(X'47500001E61000000101000040000000000000F03F0000000000000040');", "invalid_geometry_blob")]
    [InlineData(Layer + "CREATE TABLE foreign_data(id INTEGER PRIMARY KEY, parent INTEGER REFERENCES features);"
        + "INSERT INTO gpkg_contents VALUES ('foreign_data','features','foreign_data','','2026-12-12T00:00:00.000Z',NULL,NULL,NULL,NULL,4326);"
        + "INSERT INTO gpkg_geometry_columns VALUES ('foreign_data','parent','POINT',4326,0,0);"
        + "INSERT INTO foreign_data VALUES (1,99);", "sqlite_foreign_key_failed")]
    [InlineData("CREATE TABLE gpkg_extensions(id INTEGER);", "unsupported_geopackage_schema")]
    [InlineData("CREATE VIEW unsafe AS SELECT * FROM gpkg_contents;", "unsupported_sqlite_schema")]
    [InlineData("CREATE VIRTUAL TABLE unsafe USING fts5(body);", "unsupported_sqlite_schema")]
    [InlineData(Layer + "CREATE TRIGGER unsafe AFTER INSERT ON features BEGIN SELECT 1; END;", "unsupported_sqlite_schema")]
    [InlineData(Layer + "CREATE INDEX unsafe ON features(lower(properties_json));", "unsupported_sqlite_schema")]
    [InlineData(Layer + """
        WITH RECURSIVE counter(i) AS (VALUES (1) UNION ALL SELECT i+1 FROM counter WHERE i<10001)
        INSERT INTO features(fid) SELECT i FROM counter;
        """, "feature_limit")]
    public async Task RejectsInvalidOrOutsideProfile(string sql, string expected)
    {
        var result = await VerifyAsync(Fixture + sql);
        Assert.False(result.Verified);
        Assert.Equal(expected, result.FailureCode);
        Assert.Equal(0, result.FeatureCount);
    }

    [Fact]
    public async Task RejectsNonGeoPackageAndCorruptFiles()
    {
        Assert.Equal("invalid_application_id", (await VerifyAsync("CREATE TABLE ordinary(id);")).FailureCode);
        var bytes = File.ReadAllBytes(CreateDatabase(Fixture));
        await using var truncated = new MemoryStream(bytes[..^1]);
        Assert.Equal("invalid_sqlite", (await NewStager().StageAndVerifyAsync(truncated)).FailureCode);
        // Zero out the page type of the first sqlite_schema b-tree page.
        bytes[100] = 0;
        await using var corrupt = new MemoryStream(bytes);
        Assert.Equal("invalid_sqlite", (await NewStager().StageAndVerifyAsync(corrupt)).FailureCode);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
    }

    [Fact]
    public async Task RejectsOversizeAndCleansPartialFile()
    {
        var source = Path.Combine(_workspace.FullName, "oversize");
        await using (var file = File.Create(source))
            file.SetLength(PrivateGeoPackageStaging.MaximumFileBytes + 1L);
        await using var input = File.OpenRead(source);
        Assert.Equal("output_limit", (await NewStager().StageAndVerifyAsync(input)).FailureCode);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
    }

    [Fact]
    public async Task RejectsTraversalSymlinksAndExistingEntries()
    {
        var stager = NewStager();
        var verifier = new SqliteGeoPackageOutputVerifier();
        Assert.Throws<ArgumentException>(() => new PrivateGeoPackageStaging(Stage + "/../stage", verifier));
        var alias = Path.Combine(_workspace.FullName, "alias");
        Directory.CreateSymbolicLink(alias, Stage);
        Assert.Equal("staging_unavailable",
            (await new PrivateGeoPackageStaging(alias, verifier).StageAndVerifyAsync(Stream.Null)).FailureCode);
        var entry = Path.Combine(Stage, "existing.gpkg");
        await File.WriteAllTextAsync(entry, "existing");
        Assert.Equal("staging_not_empty", (await stager.StageAndVerifyAsync(Stream.Null)).FailureCode);
        Assert.Equal("existing", await File.ReadAllTextAsync(entry));
        File.Delete(entry);
        File.CreateSymbolicLink(entry, Path.Combine(_workspace.FullName, "outside.gpkg"));
        Assert.Equal("staging_not_empty", (await stager.StageAndVerifyAsync(Stream.Null)).FailureCode);
        Assert.False(File.Exists(Path.Combine(_workspace.FullName, "outside.gpkg")));
    }

    [Fact]
    public async Task CancelsAndReleasesCapacityAcrossStagingInstances()
    {
        var first = NewStager();
        var second = NewStager();
        using var cancellation = new CancellationTokenSource();
        using var input = new BlockingStream();
        var running = first.StageAndVerifyAsync(input, cancellation.Token);
        await input.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var existing = Assert.Single(Directory.GetFiles(Stage));
        Assert.Matches("^[0-9a-f]{32}\\.gpkg$", Path.GetFileName(existing));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(existing));
        Assert.Equal("staging_busy", (await second.StageAndVerifyAsync(Stream.Null)).FailureCode);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
        Assert.True((await VerifyAsync(Fixture)).Verified);
        Assert.True((await VerifyAsync(Fixture)).Verified);
    }

    [Fact]
    public async Task RejectsUnsafeDirectoryPermissions()
    {
        var stager = NewStager();
        File.SetUnixFileMode(Stage, UnixFileMode.UserRead | UnixFileMode.UserWrite |
            UnixFileMode.UserExecute | UnixFileMode.OtherExecute);
        Assert.Equal("staging_unavailable", (await stager.StageAndVerifyAsync(Stream.Null)).FailureCode);
    }

    private PrivateGeoPackageStaging NewStager()
    {
        Directory.CreateDirectory(Stage, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return new PrivateGeoPackageStaging(Stage, new SqliteGeoPackageOutputVerifier());
    }

    private async Task<GeoPortal.Application.Geospatial.GeoPackageVerificationResult> VerifyAsync(string sql)
    {
        await using var input = File.OpenRead(CreateDatabase(sql));
        var result = await NewStager().StageAndVerifyAsync(input);
        Assert.Empty(Directory.EnumerateFileSystemEntries(Stage));
        return result;
    }

    private string CreateDatabase(string sql)
    {
        var path = Path.Combine(_workspace.FullName, Guid.NewGuid().ToString("N") + ".gpkg");
        Assert.Equal(0, Open(path, out var db));
        try
        {
            var code = Execute(db, sql, IntPtr.Zero, IntPtr.Zero, out var error);
            try
            {
                Assert.True(code == 0, Marshal.PtrToStringUTF8(error));
            }
            finally
            {
                Free(error);
            }
        }
        finally
        {
            Close(db);
        }
        return path;
    }

    public void Dispose() => _workspace.Delete(recursive: true);

    private sealed class BlockingStream : MemoryStream
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool _read;

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (!_read)
            {
                _read = true;
                buffer.Span[0] = 42;
                return 1;
            }
            Entered.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return 0;
        }
    }

    [DllImport("libsqlite3.so.0", EntryPoint = "sqlite3_open")]
    private static extern int Open([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out IntPtr db);
    [DllImport("libsqlite3.so.0", EntryPoint = "sqlite3_exec")]
    private static extern int Execute(IntPtr db, [MarshalAs(UnmanagedType.LPUTF8Str)] string sql,
        IntPtr callback, IntPtr data, out IntPtr error);
    [DllImport("libsqlite3.so.0", EntryPoint = "sqlite3_close")]
    private static extern int Close(IntPtr db);
    [DllImport("libsqlite3.so.0", EntryPoint = "sqlite3_free")]
    private static extern void Free(IntPtr memory);
}
