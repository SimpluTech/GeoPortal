using GeoPortal.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit.Abstractions;
using static GeoPortal.IntegrationTests.JobClaimTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class JobQueueMigrationTests(DatabaseFixture fixture, ITestOutputHelper output)
{
    private const string ReleasedMigration = "20261203120825_InitialPostgreSql";
    private const string PendingIndex = "IX_ConversionJobs_PendingDue";
    private const string ExpiryIndex = "IX_ConversionJobs_ProcessingExpiry";

    [Fact]
    public async Task Upgrades_released_rows_and_accepts_released_inserts_then_rolls_back_additions()
    {
        var connection = await fixture.CreateDatabaseAsync(ReleasedMigration);
        var upload = await SeedAsync(connection);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token = deadline.Token;
        await using var sql = await OpenAsync(connection, token);
        for (var status = 1; status <= 4; status++)
            await InsertReleasedJobAsync(sql, upload, status, token);

        await using (var context = Context(connection))
        {
            Assert.Equal([ReleasedMigration], await context.Database.GetAppliedMigrationsAsync(token));
            await context.Database.MigrateAsync(token);
            Assert.False(context.Database.HasPendingModelChanges());
        }
        await InsertReleasedJobAsync(sql, upload, 1, token);
        await using (var upgraded = Context(connection))
        {
            var rows = await upgraded.ConversionJobs.AsNoTracking().OrderBy(x => x.Id).ToListAsync(token);
            Assert.Equal(new[] { 1, 2, 3, 4, 1 }, rows.Select(row => (int)row.Status));
            Assert.Equal(new[] { 1, 2, 3, 4 }, Enum.GetValues<ConversionJobStatus>().Select(status => (int)status));
            Assert.All(rows, job =>
            {
                Assert.Equal(upload, job.UploadedFileId);
                Assert.Equal("legacy/result", job.OutputFilePath);
                Assert.Equal("synthetic historical error", job.ErrorMessage);
                Assert.Equal("geojson", job.SourceFormat);
                Assert.Equal("gpkg", job.TargetFormat);
                Assert.Equal(ConversionJobKind.SyntheticManifest, job.Kind);
                Assert.Equal(0, job.AttemptCount);
                Assert.Null(job.NextAttemptAt);
                Assert.Null(job.LeaseToken);
                Assert.Null(job.LeaseExpiresAt);
                Assert.Null(job.FinishedAt);
                Assert.Null(job.FailureCode);
            });
            await upgraded.Database.MigrateAsync(ReleasedMigration, token);
            Assert.Equal([ReleasedMigration], await upgraded.Database.GetAppliedMigrationsAsync(token));
        }

        Assert.Equal(5L, await ScalarAsync(sql,
            """
            SELECT count(*) FROM "ConversionJobs"
            WHERE "OutputFilePath" = 'legacy/result' AND "ErrorMessage" = 'synthetic historical error'
            """, token));
        Assert.Equal(new[] { 1, 2, 3, 4, 1 }, await ScalarAsync(sql,
            """SELECT array_agg("Status" ORDER BY "Id") FROM "ConversionJobs" """, token));
        Assert.Equal(0L, await ScalarAsync(sql,
            """
            SELECT count(*) FROM information_schema.columns
            WHERE table_name = 'ConversionJobs'
              AND column_name IN ('Kind', 'AttemptCount', 'NextAttemptAt', 'LeaseToken', 'LeaseExpiresAt', 'FinishedAt', 'FailureCode')
            """, token));
        Assert.Equal(0L, await ScalarAsync(sql,
            """SELECT count(*) FROM pg_indexes WHERE indexname IN ('IX_ConversionJobs_PendingDue', 'IX_ConversionJobs_ProcessingExpiry')""",
            token));
    }

    [Fact]
    public async Task Historical_dxf_target_remains_synthetic_after_upgrade_from_the_queue_schema()
    {
        var connection = await fixture.CreateDatabaseAsync("20261205144357_ConversionJobQueueClaims");
        var upload = await SeedAsync(connection);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        await using var sql = await OpenAsync(connection, token);
        await InsertReleasedJobAsync(sql, upload, 3, token);
        await using var update = new NpgsqlCommand("""UPDATE "ConversionJobs" SET "TargetFormat" = 'dxf'""", sql);
        Assert.Equal(1, await update.ExecuteNonQueryAsync(token));

        await using var context = Context(connection);
        await context.Database.MigrateAsync(token);
        var row = await context.ConversionJobs.SingleAsync(token);
        Assert.Equal(ConversionJobKind.SyntheticManifest, row.Kind);
        Assert.Equal("dxf", row.TargetFormat);
        Assert.Equal(ConversionJobStatus.Completed, row.Status);
        Assert.Equal("legacy/result", row.OutputFilePath);
    }

    [Fact]
    public async Task Fresh_migration_tracks_constraints_and_plans_both_queue_lookups()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var upload = await SeedAsync(connection);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        await using var sql = await OpenAsync(connection, token);
        await InsertReleasedJobAsync(sql, upload, 1, token);

        await RejectConstraintAsync(sql, """UPDATE "ConversionJobs" SET "Kind" = 2""",
            "CK_ConversionJobs_Kind", token);
        await RejectConstraintAsync(sql, """UPDATE "ConversionJobs" SET "Kind" = 1, "OutputFilePath" = NULL""",
            "CK_ConversionJobs_Kind", token);
        await RejectConstraintAsync(sql, """UPDATE "ConversionJobs" SET "AttemptCount" = -1""",
            "CK_ConversionJobs_AttemptCount", token);
        await RejectConstraintAsync(sql, """UPDATE "ConversionJobs" SET "LeaseToken" = gen_random_uuid()""",
            "CK_ConversionJobs_LeasePair", token);
        await RejectConstraintAsync(sql, """UPDATE "ConversionJobs" SET "FailureCode" = 'invalid path/value'""",
            "CK_ConversionJobs_FailureCode", token);
        await using (var context = Context(connection))
        {
            Assert.False(context.Database.HasPendingModelChanges());
            var migrations = (await context.Database.GetAppliedMigrationsAsync(token)).ToArray();
            Assert.EndsWith("_ConversionJobQueueClaims", migrations[^3]);
            Assert.EndsWith("_ConversionJobKind", migrations[^2]);
            Assert.EndsWith("_ConversionJobKindProcessing", migrations[^1]);
        }

        await using (var seed = new NpgsqlCommand(
            """
            INSERT INTO "ConversionJobs"
                ("Id", "UploadedFileId", "SourceFormat", "TargetFormat", "Status", "CreatedAt",
                 "NextAttemptAt", "LeaseToken", "LeaseExpiresAt")
            SELECT gen_random_uuid(), @upload, 'geojson', 'gpkg',
                CASE WHEN i <= 200 THEN 1 WHEN i <= 400 THEN 2 ELSE 3 END,
                statement_timestamp() - make_interval(secs => i),
                CASE WHEN i BETWEEN 101 AND 200 THEN statement_timestamp() + interval '1 hour' END,
                CASE WHEN i BETWEEN 201 AND 400 THEN gen_random_uuid() END,
                CASE WHEN i BETWEEN 201 AND 300 THEN statement_timestamp() - interval '1 hour'
                     WHEN i BETWEEN 301 AND 400 THEN statement_timestamp() + interval '1 hour' END
            FROM generate_series(1, 25000) AS rows(i)
            """, sql))
        {
            seed.Parameters.AddWithValue("upload", upload);
            Assert.Equal(25000, await seed.ExecuteNonQueryAsync(token));
        }
        await ScalarAsync(sql, """ANALYZE "ConversionJobs" """, token);

        var pending = Assert.IsType<string>(await ScalarAsync(sql,
            """SELECT indexdef FROM pg_indexes WHERE indexname = 'IX_ConversionJobs_PendingDue'""", token));
        var expiry = Assert.IsType<string>(await ScalarAsync(sql,
            """SELECT indexdef FROM pg_indexes WHERE indexname = 'IX_ConversionJobs_ProcessingExpiry'""", token));
        Assert.Contains("""COALESCE("NextAttemptAt", "CreatedAt")""", pending);
        Assert.EndsWith(""", "CreatedAt", "Id") WHERE ("Status" = 1)""", pending);
        Assert.Contains("""WHERE ("Status" = 1)""", pending);
        Assert.Contains(ExpiryIndex, expiry);
        Assert.Contains("""("LeaseExpiresAt", "Id")""", expiry);
        Assert.Contains("""("Status" = 2)""", expiry);
        Assert.Contains("""("LeaseExpiresAt" IS NOT NULL)""", expiry);
        output.WriteLine($"Queue seed: 25,001 rows. Pending index {PendingIndex}: {pending}\nExpired index: {expiry}");

        await PrintPlanAsync(sql, "Pending candidate selection",
            """
            SELECT "Id" FROM "ConversionJobs"
            WHERE "Status" = 1 AND "AttemptCount" < 3
              AND COALESCE("NextAttemptAt", "CreatedAt") <= statement_timestamp()
            ORDER BY COALESCE("NextAttemptAt", "CreatedAt"), "CreatedAt", "Id"
            LIMIT 1 FOR UPDATE SKIP LOCKED
            """, token);
        await PrintPlanAsync(sql, "Proposed expired claim lookup",
            """
            SELECT "Id" FROM "ConversionJobs"
            WHERE "Status" = 2 AND "LeaseExpiresAt" IS NOT NULL
              AND "LeaseExpiresAt" <= statement_timestamp()
            ORDER BY "LeaseExpiresAt", "Id"
            LIMIT 10 FOR UPDATE SKIP LOCKED
            """, token);
    }

    private async Task PrintPlanAsync(NpgsqlConnection connection, string title, string sql, CancellationToken token)
    {
        output.WriteLine(title);
        await using var command = new NpgsqlCommand(
            "EXPLAIN (ANALYZE, BUFFERS, COSTS OFF, TIMING OFF) " + sql, connection);
        await using var rows = await command.ExecuteReaderAsync(token);
        while (await rows.ReadAsync(token))
            output.WriteLine(rows.GetString(0));
    }

    private static async Task RejectConstraintAsync(NpgsqlConnection connection, string sql, string constraint,
        CancellationToken token)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync(connection, sql, token));
        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal(constraint, exception.ConstraintName);
    }

    private static async Task InsertReleasedJobAsync(NpgsqlConnection connection, Guid upload, int status,
        CancellationToken token)
    {
        // v0.3.2 INSERT column list, before the six queue fields existed.
        const string insert = """
            INSERT INTO "ConversionJobs"
                ("Id", "CreatedAt", "ErrorMessage", "OutputFilePath", "SourceFormat", "Status", "TargetFormat", "UpdatedAt", "UploadedFileId")
            VALUES (@id, statement_timestamp(), 'synthetic historical error', 'legacy/result', 'geojson', @status, 'gpkg', NULL, @upload)
            """;
        var count = (long)(await ScalarAsync(connection, """SELECT count(*) FROM "ConversionJobs" """, token))!;
        await using var command = new NpgsqlCommand(insert, connection);
        command.Parameters.AddWithValue("id", Job((int)count + 1).Id);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("upload", upload);
        Assert.Equal(1, await command.ExecuteNonQueryAsync(token));
    }
}
