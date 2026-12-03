using System.Net;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static GeoPortal.IntegrationTests.ApiRequests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DatabaseIntegrationTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Real_migrations_provision_postgis_tables_and_the_expected_history()
    {
        await using var host = await fixture.CreateApplicationAsync();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SHOW server_version";
        Assert.StartsWith("18.", Assert.IsType<string>(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT postgis_lib_version()";
        Assert.StartsWith("3.7.", Assert.IsType<string>(await command.ExecuteScalarAsync()));
        command.CommandText = "SELECT ST_SRID(ST_SetSRID(ST_MakePoint(1, 2), 4326))";
        Assert.Equal(4326, Assert.IsType<int>(await command.ExecuteScalarAsync()));
        command.CommandText = """
            SELECT array_agg(table_name::text ORDER BY table_name)
            FROM information_schema.tables
            WHERE table_schema = 'public'
            AND table_name IN ('Customers', 'Projects', 'Licences', 'UploadedFiles', 'ConversionJobs')
            """;
        Assert.Equal(["ConversionJobs", "Customers", "Licences", "Projects", "UploadedFiles"],
            Assert.IsType<string[]>(await command.ExecuteScalarAsync()));
        command.CommandText = """SELECT "ProductVersion" FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261203120825_InitialPostgreSql'""";
        Assert.Equal("10.0.9", Assert.IsType<string>(await command.ExecuteScalarAsync()));
        command.CommandText = """
            SELECT count(*) FROM information_schema.referential_constraints
            WHERE constraint_schema = 'public' AND delete_rule = 'CASCADE'
            AND constraint_name IN (
                'FK_Projects_Customers_CustomerId', 'FK_Licences_Customers_CustomerId',
                'FK_UploadedFiles_Projects_ProjectId', 'FK_ConversionJobs_UploadedFiles_UploadedFileId'
            )
            """;
        Assert.Equal(4L, Assert.IsType<long>(await command.ExecuteScalarAsync()));
        Assert.False(await WithDatabase(host, db => Task.FromResult(db.Database.HasPendingModelChanges())));
    }

    [Fact]
    public async Task Round_trips_utc_guid_and_enum_then_cascades_related_test_rows()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var uploaded = await Upload(client, projectId.ToString());
        var fileId = Id(uploaded);
        var job = await Post(client, "/api/conversion-jobs", new { uploadedFileId = fileId, targetFormat = "gpkg" });
        var jobId = Id(job);
        var instant = new DateTime(2025, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        var customerId = await WithDatabase(host, async db =>
        {
            var id = await db.Projects.Where(project => project.Id == projectId)
                .Select(project => project.CustomerId).SingleAsync();
            db.Licences.Add(new Licence { CustomerId = id, LicenceKey = "SYNTHETIC", ExpiryDate = instant });
            await db.SaveChangesAsync();
            return id;
        });
        await WithDatabase(host, async db =>
        {
            var record = await db.ConversionJobs.AsNoTracking().SingleAsync();
            Assert.Equal(jobId, record.Id);
            Assert.Equal(fileId, record.UploadedFileId);
            Assert.Equal(ConversionJobStatus.Pending, record.Status);
            Assert.Equal(DateTimeKind.Utc, record.CreatedAt.Kind);
            var licence = await db.Licences.AsNoTracking().SingleAsync();
            Assert.Equal(instant, licence.ExpiryDate);
            Assert.Equal(DateTimeKind.Utc, licence.ExpiryDate.Kind);
            Assert.Equal(1, await db.Customers.Where(customer => customer.Id == customerId).ExecuteDeleteAsync());
            Assert.False(await db.Projects.AnyAsync());
            Assert.False(await db.UploadedFiles.AnyAsync());
            Assert.False(await db.ConversionJobs.AnyAsync());
            Assert.False(await db.Licences.AnyAsync());
            return true;
        });

        await Get(client, $"/api/customers/{customerId}", HttpStatusCode.NotFound);
    }
}
