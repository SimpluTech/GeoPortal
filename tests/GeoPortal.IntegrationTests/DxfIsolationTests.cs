using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static GeoPortal.IntegrationTests.ApiRequests;
using static GeoPortal.IntegrationTests.JobClaimTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DxfIsolationTests(DatabaseFixture fixture)
{
    // Frozen from 719d3bc, GeoPortal.Infrastructure/Jobs/PostgresJobClaimer.cs.
    private const string ClaimSql = """
        WITH candidate AS (
            SELECT "Id"
            FROM "ConversionJobs"
            WHERE "Status" = 1
              AND "AttemptCount" < @attemptLimit
              AND COALESCE("NextAttemptAt", "CreatedAt") <= statement_timestamp()
            ORDER BY COALESCE("NextAttemptAt", "CreatedAt"), "CreatedAt", "Id"
            LIMIT 1
            FOR UPDATE SKIP LOCKED
        )
        UPDATE "ConversionJobs" AS job
        SET "Status" = 2,
            "AttemptCount" = job."AttemptCount" + 1,
            "LeaseToken" = @token,
            "LeaseExpiresAt" = clock_timestamp() + make_interval(secs => @leaseSeconds),
            "NextAttemptAt" = NULL,
            "UpdatedAt" = clock_timestamp()
        FROM candidate
        WHERE job."Id" = candidate."Id"
        RETURNING job."Id", job."UploadedFileId", job."SourceFormat", job."TargetFormat",
                  job."AttemptCount", job."LeaseToken", job."LeaseExpiresAt"
        """;

    private static NpgsqlCommand LegacyClaim(NpgsqlConnection connection, Guid token)
    {
        var command = new NpgsqlCommand(ClaimSql, connection);
        command.Parameters.AddWithValue("attemptLimit", 3);
        command.Parameters.AddWithValue("leaseSeconds", 60);
        command.Parameters.AddWithValue("token", token);
        return command;
    }

    [Fact]
    public async Task Default_claims_never_acquire_the_genuine_row_and_legacy_claims_cannot_complete_it()
    {
        await using var api = await fixture.CreateApplicationAsync();
        using var client = api.CreateClient();
        var uploadedFileId = Id(await Upload(client, (await Project(client)).ToString()));
        async Task<Guid> Register(string targetFormat) =>
            Id(await Post(client, "/api/conversion-jobs", new { uploadedFileId, targetFormat }));

        var genuine = await Register("dxf");
        var first = await Register("gpkg");
        var second = await Register("gpkg");
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        await using var db = Context(api.ConnectionString);
        // Force a known order even if the host clock has coarse resolution.
        await db.ConversionJobs.Where(j => j.Id == first)
            .ExecuteUpdateAsync(set => set.SetProperty(j => j.NextAttemptAt, DateTime.UnixEpoch), token);

        await using var old = await OpenAsync(api.ConnectionString, token);
        using var host = ManifestTestHost.Build(api.ConnectionString, api.StorageRoot);
        await using var scope = host.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>();
        await using (var transaction = await old.BeginTransactionAsync(token))
        {
            await using var legacy = LegacyClaim(old, Guid.NewGuid());
            Assert.Equal(first, await legacy.ExecuteScalarAsync(token));
            // The legacy transaction holds the first row until after the new claim commits.
            var claim = await current.TryClaimAsync(token);
            Assert.Equal(second, claim!.JobId);
            Assert.Equal(ConversionJobKind.SyntheticManifest, claim.Kind);
            await transaction.CommitAsync(token);
        }

        // The default claimer never acquires the genuine row, even when it is the only candidate.
        Assert.Null(await current.TryClaimAsync(token));
        var pending = await db.ConversionJobs.AsNoTracking().SingleAsync(j => j.Id == genuine, token);
        Assert.Equal(ConversionJobStatus.Pending, pending.Status);
        Assert.Equal(0, pending.AttemptCount);
        Assert.Null(pending.LeaseToken);

        // M4.2 relaxed the database check, so an unfiltered pre-M4.1 claim query can now lease the genuine row.
        // This is why older Worker binaries must be stopped before the migration. The check still
        // refuses to let any legacy path complete it or give it output.
        var rejected = new JobOwnership(genuine, Guid.NewGuid());
        await using (var attempt = LegacyClaim(old, rejected.LeaseToken))
            Assert.Equal(genuine, await attempt.ExecuteScalarAsync(token));
        var lifecycle = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        // Neither legacy completion path may succeed: each either throws or reports a non-applied outcome.
        foreach (var attempt in new Func<Task<JobTransitionOutcome>>[]
        {
            () => lifecycle.CompleteSyntheticAsync(rejected, token),
            () => lifecycle.CompleteAsync(rejected, token, new PrivateJobOutput(rejected))
        })
        {
            JobTransitionOutcome? outcome = null;
            var thrown = await Record.ExceptionAsync(async () => outcome = await attempt());
            Assert.True(thrown is not null || outcome != JobTransitionOutcome.Applied);
        }
        var leased = await db.ConversionJobs.AsNoTracking().SingleAsync(j => j.Id == genuine, token);
        Assert.Equal(ConversionJobKind.GeoJsonDxfDegreesV1, leased.Kind);
        Assert.Equal(ConversionJobStatus.Processing, leased.Status);
        Assert.Null(leased.OutputFilePath);
        Assert.Null(leased.FinishedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Downgrade_and_registration_cannot_both_commit(bool registerFirst)
    {
        await using var api = await fixture.CreateApplicationAsync();
        using var client = api.CreateClient();
        var upload = Id(await Upload(client, (await Project(client)).ToString()));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = deadline.Token;
        await using var scope = api.Services.CreateAsyncScope();
        var registration = scope.ServiceProvider.GetRequiredService<GeoPortalDbContext>();
        var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobService>();
        await registration.Database.OpenConnectionAsync(token);
        await using var migration = Context(api.ConnectionString);
        await migration.Database.OpenConnectionAsync(token);
        var writerPid = ((NpgsqlConnection)registration.Database.GetDbConnection()).ProcessID;
        var migrationPid = ((NpgsqlConnection)migration.Database.GetDbConnection()).ProcessID;
        await using var observer = await OpenAsync(api.ConnectionString, token);
        Task Downgrade() => migration.Database.MigrateAsync("20261205144357_ConversionJobQueueClaims", token);

        if (registerFirst)
        {
            await using var transaction = await registration.Database.BeginTransactionAsync(token);
            var result = await jobs.CreateAsync(new() { UploadedFileId = upload, TargetFormat = "dxf" }, token);
            Assert.NotNull(result.Job);
            var downgrade = Downgrade();
            await WaitForLock(observer, migrationPid, "AccessExclusiveLock", token);
            await transaction.CommitAsync(token);
            var rejected = await Assert.ThrowsAsync<PostgresException>(() => downgrade);
            Assert.Equal("P0001", rejected.SqlState);
            var row = await registration.ConversionJobs.AsNoTracking().SingleAsync(token);
            Assert.Equal(result.Job.Id, row.Id);
            Assert.Equal(ConversionJobKind.GeoJsonDxfDegreesV1, row.Kind);
        }
        else
        {
            // Hold a reader until the downgrade queues first and the INSERT queues behind it.
            await using var gate = await OpenAsync(api.ConnectionString, token);
            await using var transaction = await gate.BeginTransactionAsync(token);
            await using var read = new NpgsqlCommand("""SELECT 1 FROM "ConversionJobs" LIMIT 1""", gate);
            await read.ExecuteScalarAsync(token);
            var downgrade = Downgrade();
            await WaitForLock(observer, migrationPid, "AccessExclusiveLock", token);
            var insert = jobs.CreateAsync(new() { UploadedFileId = upload, TargetFormat = "dxf" }, token);
            await WaitForLock(observer, writerPid, "RowExclusiveLock", token);
            await transaction.CommitAsync(token);
            // The downgrade spans two migrations. A queued INSERT may run between them. Either the downgrade
            // wins and the INSERT fails, or the INSERT wins and the downgrade refuses. Never both.
            var downgradeFailure = await Record.ExceptionAsync(() => downgrade);
            var insertFailure = await Record.ExceptionAsync(() => insert);
            if (downgradeFailure is null)
            {
                var rejected = Assert.IsType<DbUpdateException>(insertFailure);
                Assert.Equal(PostgresErrorCodes.UndefinedColumn, Assert.IsType<PostgresException>(rejected.InnerException).SqlState);
                Assert.Equal(0L, await ScalarAsync(observer, """SELECT count(*) FROM "ConversionJobs" """, token));
            }
            else
            {
                Assert.Equal("P0001", Assert.IsType<PostgresException>(downgradeFailure).SqlState);
                Assert.Null(insertFailure);
                Assert.Equal(1L, await ScalarAsync(observer, """SELECT count(*) FROM "ConversionJobs" WHERE "Kind" = 1""", token));
            }
        }
    }

    private static async Task WaitForLock(NpgsqlConnection observer, int pid, string mode,
        CancellationToken token)
    {
        const string sql = """
            SELECT EXISTS (SELECT FROM pg_locks WHERE pid = @pid AND mode = @mode
                AND relation = '"ConversionJobs"'::regclass AND NOT granted)
            """;
        await using var command = new NpgsqlCommand(sql, observer);
        command.Parameters.AddWithValue("pid", pid);
        command.Parameters.AddWithValue("mode", mode);
        while (await command.ExecuteScalarAsync(token) is not true)
            await Task.Delay(20, token);
    }
}
