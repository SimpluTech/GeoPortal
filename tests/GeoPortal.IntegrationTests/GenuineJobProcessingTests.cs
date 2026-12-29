using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using static GeoPortal.IntegrationTests.JobClaimTests;
using static GeoPortal.IntegrationTests.JobLifecycleTests;

namespace GeoPortal.IntegrationTests;

// M4.2. Disposable synthetic databases and temporary storage only. Genuine jobs never produce output.
[Collection(PostgreSqlCollection.Name)]
public sealed class GenuineJobProcessingTests(DatabaseFixture fixture)
{
    private const string Point = """{"type":"Feature","geometry":{"type":"Point","coordinates":[1,2]},"properties":null}""";
    private const string Bowtie = """{"type":"Feature","geometry":{"type":"Polygon","coordinates":[[[0,0],[2,2],[2,0],[0,2],[0,0]]]},"properties":null}""";
    private static readonly DateTime Origin = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private const string PreviousKindMigration = "20261216230945_ConversionJobKind";

    private static ConversionJob Genuine(int number, ConversionJobStatus status = ConversionJobStatus.Pending) =>
        new()
        {
            Id = new Guid(number, 0, 0, new byte[8]), CreatedAt = Origin.AddDays(number), SourceFormat = "geojson",
            TargetFormat = "dxf", Kind = ConversionJobKind.GeoJsonDxfDegreesV1, Status = status
        };

    private static ServiceProvider Claimers(string connection, string? optIn)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["JobClaims:ClaimGeoJsonDxf"] = optIn }).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddGeoPortalDatabase(connection).AddGeoPortalJobClaims(config);
        return services.BuildServiceProvider();
    }

    private static async Task<string> SeedInputAsync(string connection, string root, byte[] bytes, params ConversionJob[] jobs)
    {
        var id = await SeedAsync(connection, jobs);
        await using var db = Context(connection);
        var upload = await db.UploadedFiles.SingleAsync(row => row.Id == id);
        upload.StoredFileName = $"{Guid.NewGuid():N}.geojson";
        upload.FilePath = $"v1/{upload.ProjectId:N}/{upload.StoredFileName}";
        upload.FileSizeBytes = bytes.Length;
        await db.SaveChangesAsync();
        var path = Path.Combine(root, upload.FilePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    private static async Task<ConversionJob> WaitAsync(string connection, Guid id, Func<ConversionJob, bool> done,
        CancellationToken token)
    {
        while (true)
        {
            var row = await RowAsync(connection, id, token);
            if (done(row))
                return row;
            await Task.Delay(80, token);
        }
    }

    [Fact]
    public async Task Kind_one_claiming_is_off_by_default_and_requires_an_explicit_valid_opt_in()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Genuine(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        foreach (var off in new string?[] { null, "false" })
        {
            await using var closed = Claimers(connection, off);
            await using var scope = closed.CreateAsyncScope();
            Assert.Null(await scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>().TryClaimAsync(deadline.Token));
        }
        Assert.Equal(ConversionJobStatus.Pending, (await RowAsync(connection, Genuine(1).Id, deadline.Token)).Status);

        await using (var bad = Claimers(connection, "yes"))
            Assert.Throws<FormatException>(() => bad.GetRequiredService<IOptions<JobClaimOptions>>().Value);

        await using var open = Claimers(connection, "true");
        await using var opened = open.CreateAsyncScope();
        var claim = await opened.ServiceProvider.GetRequiredService<IConversionJobClaimer>().TryClaimAsync(deadline.Token);
        Assert.Equal(Genuine(1).Id, claim!.JobId);
        Assert.Equal(ConversionJobKind.GeoJsonDxfDegreesV1, claim.Kind);
        Assert.Equal(1, claim.AttemptCount);
        Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, claim.JobId, deadline.Token)).Status);
    }

    [Fact]
    public async Task Default_claims_skip_a_genuine_row_that_sits_between_older_and_newer_synthetic_rows()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var synthetic = Job(2, created: 0); // older than the genuine row
        var genuine = Genuine(3);
        genuine.CreatedAt = Origin.AddDays(1);
        await SeedAsync(connection, synthetic, genuine, Job(4, created: 2));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var defaults = Claimers(connection, null);
        await using var scope = defaults.CreateAsyncScope();
        var claimer = scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>();
        Assert.Equal(synthetic.Id, (await claimer.TryClaimAsync(deadline.Token))!.JobId);
        Assert.Equal(Job(4).Id, (await claimer.TryClaimAsync(deadline.Token))!.JobId);
        Assert.Null(await claimer.TryClaimAsync(deadline.Token));
        Assert.Equal(ConversionJobStatus.Pending, (await RowAsync(connection, genuine.Id, deadline.Token)).Status);
    }

    [Fact]
    public void Activation_rejects_a_malformed_opt_in_and_registers_nothing_without_development_activation()
    {
        var malformed = ManifestTestHost.Configure("Host=localhost;Port=5435;Database=geoportal", Path.GetTempPath(), true);
        malformed.Configuration["JobClaims:ClaimGeoJsonDxf"] = "yes";
        malformed.Configuration["DevelopmentManifest:Enabled"] = "true";
        Assert.ThrowsAny<Exception>(() => GeoPortal.Worker.DevelopmentManifestActivation.AddDevelopmentManifestWorker(malformed));

        var inactive = ManifestTestHost.Configure("Host=localhost;Port=5435;Database=geoportal", Path.GetTempPath(), true);
        inactive.Configuration["DevelopmentManifest:Enabled"] = "false";
        Assert.False(GeoPortal.Worker.DevelopmentManifestActivation.AddDevelopmentManifestWorker(inactive));
        Assert.DoesNotContain(inactive.Services, d => d.ServiceType == typeof(IConversionJobProcessor));
        Assert.DoesNotContain(inactive.Services, d => d.ServiceType == typeof(KindRoutedJobProcessor));
    }

    [Theory]
    [InlineData("Pending", null, true)]
    [InlineData("Processing", null, true)]
    [InlineData("Failed", null, true)]
    [InlineData("Completed", null, false)]
    [InlineData("Failed", "results/v1/x/y/result.json", false)]
    public async Task Database_check_allows_genuine_queue_states_but_never_completion_or_output(
        string status, string? output, bool allowed)
    {
        var connection = await fixture.CreateDatabaseAsync();
        var job = Genuine(7, Enum.Parse<ConversionJobStatus>(status));
        job.OutputFilePath = output;
        if (job.Status == ConversionJobStatus.Processing)
        {
            job.AttemptCount = 1;
            job.LeaseToken = Guid.NewGuid();
            job.LeaseExpiresAt = DateTime.UtcNow.AddMinutes(5);
        }
        if (allowed)
            await SeedAsync(connection, job);
        else
        {
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync(connection, job));
            var pg = Assert.IsType<PostgresException>(error.InnerException);
            Assert.Equal("CK_ConversionJobs_Kind", pg.ConstraintName);
        }
    }

    [Theory]
    [InlineData("geojson", "gpkg")]
    [InlineData("gpkg", "dxf")]
    public async Task Database_check_still_pins_genuine_rows_to_geojson_and_dxf(string source, string target)
    {
        var connection = await fixture.CreateDatabaseAsync();
        var job = Genuine(8);
        job.SourceFormat = source;
        job.TargetFormat = target;
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync(connection, job));
        Assert.Equal("CK_ConversionJobs_Kind", Assert.IsType<PostgresException>(error.InnerException).ConstraintName);
    }

    [Fact]
    public async Task Upgrade_preserves_pending_genuine_rows_and_downgrade_is_blocked_once_one_is_processed()
    {
        var connection = await fixture.CreateDatabaseAsync(PreviousKindMigration);
        await SeedAsync(connection, Genuine(1), Genuine(2));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        await using (var db = Context(connection))
            await db.Database.MigrateAsync(token);
        foreach (var number in new[] { 1, 2 })
            Assert.Equal(ConversionJobStatus.Pending, (await RowAsync(connection, Genuine(number).Id, token)).Status);

        await using var observer = await OpenAsync(connection, token);
        Assert.Contains("ANY (ARRAY[", (string)(await ScalarAsync(observer,
            """SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'CK_ConversionJobs_Kind'""", token))!);

        await using (var db = Context(connection))
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"""UPDATE "ConversionJobs" SET "Status" = 4, "FailureCode" = 'native_conversion_unavailable', "FinishedAt" = now() WHERE "Id" = {Genuine(1).Id}""", token);
        await using var downgrade = Context(connection);
        var refused = await Assert.ThrowsAsync<PostgresException>(() => downgrade.Database.MigrateAsync(PreviousKindMigration, token));
        Assert.Equal("P0001", refused.SqlState);
        Assert.Contains("ANY (ARRAY[", (string)(await ScalarAsync(observer,
            """SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'CK_ConversionJobs_Kind'""", token))!);
        Assert.Equal(2L, await ScalarAsync(observer, """SELECT count(*) FROM "ConversionJobs" """, token));
    }

    [Fact]
    public async Task Downgrade_is_allowed_while_every_genuine_row_is_still_pristine_and_upgrade_repeats()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Genuine(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        await using var db = Context(connection);
        await db.Database.MigrateAsync(PreviousKindMigration, token);
        await using var observer = await OpenAsync(connection, token);
        Assert.Contains("\"AttemptCount\" = 0", (string)(await ScalarAsync(observer,
            """SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'CK_ConversionJobs_Kind'""", token))!);
        await db.Database.MigrateAsync(token);
        Assert.Contains("ANY (ARRAY[", (string)(await ScalarAsync(observer,
            """SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'CK_ConversionJobs_Kind'""", token))!);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Worker_ends_each_genuine_job_deterministically_without_output_and_keeps_synthetic_manifests()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var root = new TempRoot();
        var valid = Genuine(1); var broken = Genuine(2); var bowtie = Genuine(3); var missing = Genuine(4);
        await SeedInputAsync(connection, root.Path, System.Text.Encoding.UTF8.GetBytes(Point), valid);
        await SeedInputAsync(connection, root.Path, "{not json"u8.ToArray(), broken);
        await SeedInputAsync(connection, root.Path, System.Text.Encoding.UTF8.GetBytes(Bowtie), bowtie);
        File.Delete(await SeedInputAsync(connection, root.Path, System.Text.Encoding.UTF8.GetBytes(Point), missing));
        var synthetic = Job(5);
        await SeedInputAsync(connection, root.Path, "synthetic manifest input\n"u8.ToArray(), synthetic);

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        using var host = ManifestTestHost.Build(connection, root.Path, claimGeoJsonDxf: true);
        await host.StartAsync(token);
        try
        {
            var done = async (ConversionJob job, ConversionJobStatus status) =>
                await WaitAsync(connection, job.Id, row => row.Status == status, token);
            var rows = new Dictionary<string, ConversionJob>
            {
                ["valid"] = await done(valid, ConversionJobStatus.Failed),
                ["broken"] = await done(broken, ConversionJobStatus.Failed),
                ["bowtie"] = await done(bowtie, ConversionJobStatus.Failed),
                ["missing"] = await done(missing, ConversionJobStatus.Failed)
            };
            Assert.Equal("native_conversion_unavailable", rows["valid"].FailureCode);
            Assert.Equal("invalid_json", rows["broken"].FailureCode);
            Assert.Equal("invalid_topology", rows["bowtie"].FailureCode);
            Assert.Equal("missing_input", rows["missing"].FailureCode);
            Assert.All(rows.Values, row =>
            {
                Assert.Equal(1, row.AttemptCount);
                Assert.Null(row.OutputFilePath);
                Assert.Null(row.LeaseToken);
                Assert.NotNull(row.FinishedAt);
            });

            var manifest = await done(synthetic, ConversionJobStatus.Completed);
            Assert.NotNull(manifest.OutputFilePath);
            var results = Directory.GetFiles(Path.Combine(root.Path, "results"), "*", SearchOption.AllDirectories);
            Assert.Single(results);
        }
        finally { await host.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Shutdown_releases_a_genuine_job_for_retry_and_a_new_worker_finishes_it()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var root = new TempRoot();
        var job = Genuine(1);
        await SeedInputAsync(connection, root.Path, System.Text.Encoding.UTF8.GetBytes(Point), job);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        using (var first = ManifestTestHost.Build(connection, root.Path, claimGeoJsonDxf: true,
            decorate: inner => new BlockFirstAttempt(inner)))
        {
            await first.StartAsync(token);
            await WaitAsync(connection, job.Id, row => row.Status == ConversionJobStatus.Processing, token);
            await first.StopAsync(CancellationToken.None);
        }
        var released = await RowAsync(connection, job.Id, token);
        Assert.Equal(ConversionJobStatus.Pending, released.Status);
        Assert.Equal("worker_stopping", released.FailureCode);
        Assert.Equal(1, released.AttemptCount);
        Assert.Null(released.OutputFilePath);

        using var second = ManifestTestHost.Build(connection, root.Path, claimGeoJsonDxf: true);
        await second.StartAsync(token);
        try
        {
            var finished = await WaitAsync(connection, job.Id, row => row.Status == ConversionJobStatus.Failed, token);
            Assert.Equal("native_conversion_unavailable", finished.FailureCode);
            Assert.Equal(2, finished.AttemptCount);
            Assert.Null(finished.OutputFilePath);
        }
        finally { await second.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Lost_lease_publishes_nothing_and_recovery_reprocesses_with_the_next_owner()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var root = new TempRoot();
        var job = Genuine(1);
        await SeedInputAsync(connection, root.Path, System.Text.Encoding.UTF8.GetBytes(Point), job);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var token = deadline.Token;
        var signals = new AttemptSignals();
        using var host = ManifestTestHost.Build(connection, root.Path, claimGeoJsonDxf: true,
            decorate: inner => new ObservedAttempts(inner, signals));
        await host.StartAsync(token);
        try
        {
            // Every wait below is on an observed event, bounded by the test deadline. None is a fixed delay.
            var original = await signals.FirstStarted.Task.WaitAsync(token);
            var running = await RowAsync(connection, job.Id, token);
            Assert.Equal(ConversionJobStatus.Processing, running.Status);
            Assert.Equal(original, running.LeaseToken);
            Assert.Equal(1, running.AttemptCount);

            var thief = Guid.NewGuid();
            await using (var db = Context(connection))
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""UPDATE "ConversionJobs" SET "LeaseToken" = {thief}, "LeaseExpiresAt" = clock_timestamp() + interval '1 hour' WHERE "Id" = {job.Id}""", token);

            // The Worker's own renewal discovers the loss and cancels the original attempt.
            await signals.FirstCancelled.Task.WaitAsync(token);

            // The original owner can no longer touch the row, whatever the attempt tries to report.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var lifecycle = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
                var stale = new JobOwnership(job.Id, original);
                Assert.Equal(JobTransitionOutcome.LostOwnership, await lifecycle.RenewAsync(stale, token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await lifecycle.FailAsync(stale, "late_attempt_result", token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await lifecycle.RetryAsync(stale, "late_attempt_result", token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await lifecycle.CompleteSyntheticAsync(stale, token));
                Assert.Equal(JobTransitionOutcome.LostOwnership,
                    await lifecycle.CompleteAsync(stale, token, new PrivateJobOutput(stale)));
            }
            var held = await RowAsync(connection, job.Id, token);
            Assert.Equal(ConversionJobStatus.Processing, held.Status);
            Assert.Equal(thief, held.LeaseToken);
            Assert.Null(held.OutputFilePath);

            // Recovery gives the job to a new owner. Only that owner performs the terminal transition.
            await ExpireAsync(connection, job.Id, token);
            var second = await signals.SecondStarted.Task.WaitAsync(token);
            var finished = await WaitAsync(connection, job.Id, row => row.Status == ConversionJobStatus.Failed, token);
            Assert.NotEqual(original, second);
            Assert.NotEqual(thief, second);
            // A late result from the first attempt would have produced this code. It must never appear.
            Assert.Equal("native_conversion_unavailable", finished.FailureCode);
            Assert.Equal(2, finished.AttemptCount);
            Assert.Null(finished.LeaseToken);
            Assert.Null(finished.OutputFilePath);
            Assert.NotNull(finished.FinishedAt);
            Assert.False(Directory.Exists(Path.Combine(root.Path, "results")));

            // After the terminal transition no earlier owner can change anything.
            await using var after = host.Services.CreateAsyncScope();
            var finalLifecycle = after.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
            foreach (var old in new[] { original, thief, second })
                Assert.Equal(JobTransitionOutcome.LostOwnership,
                    await finalLifecycle.FailAsync(new JobOwnership(job.Id, old), "late_attempt_result", token));
            Assert.Equal("native_conversion_unavailable", (await RowAsync(connection, job.Id, token)).FailureCode);
        }
        finally { await host.StopAsync(CancellationToken.None); }
    }

    private sealed class AttemptSignals
    {
        public TaskCompletionSource<Guid> FirstStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource FirstCancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<Guid> SecondStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // Attempt one blocks until the Worker cancels it, then returns a late failure that must be discarded.
    private sealed class ObservedAttempts(IConversionJobProcessor inner, AttemptSignals signals) : IConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            if (claim.AttemptCount != 1)
            {
                signals.SecondStarted.TrySetResult(claim.LeaseToken);
                return await inner.ProcessAsync(claim, cancellationToken);
            }

            signals.FirstStarted.TrySetResult(claim.LeaseToken);
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
            catch (OperationCanceledException)
            {
                signals.FirstCancelled.TrySetResult();
                return new(ProcessingOutcome.PermanentFailure, "late_attempt_result");
            }
            throw new InvalidOperationException("Unreachable.");
        }
    }

    private sealed class BlockFirstAttempt(IConversionJobProcessor inner) : IConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            if (claim.AttemptCount == 1)
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return await inner.ProcessAsync(claim, cancellationToken);
        }
    }

    private sealed class TempRoot : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("geoportal-integration-genuine-");
        public string Path => _directory.FullName;
        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
