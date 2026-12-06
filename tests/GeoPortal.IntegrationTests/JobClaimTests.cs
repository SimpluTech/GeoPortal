using System.Data.Common;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Jobs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class JobClaimTests(DatabaseFixture fixture)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly DateTime Origin = DateTime.UnixEpoch;

    [Fact]
    public async Task Empty_queue_returns_no_claim()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        Assert.Null(await Claimer(scope).TryClaimAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Claims_in_due_creation_and_id_order_and_excludes_ineligible_jobs()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await using var services = Services(connection, leaseSeconds: "45", attempts: "2");
        await using var scope = services.CreateAsyncScope();
        var scheduled = Job(1, created: 3, due: 1);
        var earlierCreated = Job(2, created: 1);
        var smallerId = Job(3, created: 2);
        var largerId = Job(4, created: 2);
        var exhausted = Job(5, attempts: 2);
        var future = Job(6);
        future.NextAttemptAt = DateTime.UtcNow.AddDays(1);
        var completed = Job(7, status: ConversionJobStatus.Completed);
        var failed = Job(8, status: ConversionJobStatus.Failed);
        var processing = Job(9, status: ConversionJobStatus.Processing);
        await SeedAsync(connection, largerId, scheduled, smallerId, earlierCreated, exhausted, future,
            completed, failed, processing);
        using var deadline = new CancellationTokenSource(Wait);
        await using var db = await OpenAsync(connection, deadline.Token);
        var dbBefore = (DateTime)(await ScalarAsync(db, "SELECT clock_timestamp()", deadline.Token))!;

        var tokens = new HashSet<Guid>();
        foreach (var job in new[] { earlierCreated, scheduled, smallerId, largerId })
        {
            var claim = await Claimer(scope).TryClaimAsync(deadline.Token);
            Assert.NotNull(claim);
            Assert.Equal(job.Id, claim.JobId);
            Assert.Equal(job.UploadedFileId, claim.UploadedFileId);
            Assert.Equal((job.SourceFormat, job.TargetFormat), (claim.SourceFormat, claim.TargetFormat));
            Assert.Equal(1, claim.AttemptCount);
            Assert.NotEqual(Guid.Empty, claim.LeaseToken);
            Assert.True(tokens.Add(claim.LeaseToken));
            var dbAfter = (DateTime)(await ScalarAsync(db, "SELECT clock_timestamp()", deadline.Token))!;
            Assert.Equal(DateTimeKind.Utc, claim.LeaseExpiresAt.Kind);
            Assert.InRange(claim.LeaseExpiresAt, dbBefore.AddSeconds(45), dbAfter.AddSeconds(45));
            await using var reader = Context(connection);
            var persisted = await reader.ConversionJobs.AsNoTracking().SingleAsync(x => x.Id == job.Id, deadline.Token);
            Assert.Equal(ConversionJobStatus.Processing, persisted.Status);
            Assert.Equal(claim.LeaseToken, persisted.LeaseToken);
            Assert.Equal(claim.LeaseExpiresAt, persisted.LeaseExpiresAt);
            Assert.NotNull(persisted.UpdatedAt);
            Assert.Null(persisted.NextAttemptAt);
        }
        Assert.Null(await Claimer(scope).TryClaimAsync(deadline.Token));
        await using var final = Context(connection);
        foreach (var job in new[] { exhausted, future, completed, failed, processing })
        {
            var saved = await final.ConversionJobs.FindAsync([job.Id], deadline.Token);
            Assert.Equal(job.Status, saved!.Status);
            Assert.Equal(job.AttemptCount, saved.AttemptCount);
            Assert.Null(saved.LeaseToken);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Independent_claim_connections_compete_while_the_oldest_row_is_locked(bool twoJobs)
    {
        var connection = await fixture.CreateDatabaseAsync();
        var firstJob = Job(1);
        var secondJob = Job(2);
        await SeedAsync(connection, twoJobs ? [firstJob, secondJob] : [firstJob]);
        var gate = new CommitGate();
        await using var firstServices = Services(connection, gate);
        await using var secondServices = Services(connection);
        await using var firstScope = firstServices.CreateAsyncScope();
        await using var secondScope = secondServices.CreateAsyncScope();
        using var deadline = new CancellationTokenSource(Wait);
        var firstTask = Claimer(firstScope).TryClaimAsync(deadline.Token);
        try
        {
            var pid = await gate.Backend.Task.WaitAsync(deadline.Token);
            await using var probe = await OpenAsync(connection, deadline.Token);
            Assert.NotEqual(pid, probe.ProcessID);
            var second = await Claimer(secondScope).TryClaimAsync(deadline.Token);
            if (twoJobs)
            {
                Assert.NotNull(second);
                Assert.Equal(secondJob.Id, second.JobId);
            }
            else
                Assert.Null(second);
        }
        finally
        {
            gate.Release.TrySetResult();
        }

        var first = await firstTask;
        Assert.NotNull(first);
        Assert.Equal(firstJob.Id, first.JobId);
        await using var db = Context(connection);
        Assert.Equal(twoJobs ? 2 : 1, await db.ConversionJobs.CountAsync(
            job => job.Status == ConversionJobStatus.Processing && job.AttemptCount == 1, deadline.Token));
    }

    [Fact]
    public async Task Skips_oldest_row_locked_in_a_separate_transaction()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1), Job(2));
        using var deadline = new CancellationTokenSource(Wait);
        await using var locker = await OpenAsync(connection, deadline.Token);
        await using var locked = await locker.BeginTransactionAsync(deadline.Token);
        await using var statement = new NpgsqlCommand(
            """SELECT "Id" FROM "ConversionJobs" ORDER BY "Id" LIMIT 1 FOR UPDATE""", locker, locked);
        Assert.Equal(Job(1).Id, await statement.ExecuteScalarAsync(deadline.Token));

        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var skipped = await Claimer(scope).TryClaimAsync(deadline.Token);
        Assert.NotNull(skipped);
        Assert.Equal(Job(2).Id, skipped.JobId);
        await locked.RollbackAsync(deadline.Token);
        var released = await Claimer(scope).TryClaimAsync(deadline.Token);
        Assert.NotNull(released);
        Assert.Equal(Job(1).Id, released.JobId);
    }

    [Theory]
    [InlineData(CommitFault.Rollback)]
    [InlineData(CommitFault.Cancel)]
    [InlineData(CommitFault.Unconfirmed)]
    [InlineData(CommitFault.Acknowledgement)]
    [InlineData(CommitFault.Expired)]
    public async Task Only_confirmed_live_ownership_can_leave_the_claim_adapter(CommitFault fault)
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1, attempts: 1));
        using var deadline = new CancellationTokenSource(Wait);
        var interceptor = new FaultAtCommit(fault, connection, deadline);
        await using var services = Services(connection, interceptor);
        await using var scope = services.CreateAsyncScope();
        var claimer = Claimer(scope);

        if (fault == CommitFault.Cancel)
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => claimer.TryClaimAsync(deadline.Token));
        else
        {
            var claim = await claimer.TryClaimAsync(deadline.Token);
            if (fault == CommitFault.Acknowledgement)
            {
                Assert.NotNull(claim);
                Assert.Equal(Job(1).Id, claim.JobId);
                Assert.Equal(2, claim.AttemptCount);
            }
            else
                Assert.Null(claim);
        }

        Assert.True(interceptor.Injected);
        await using var db = Context(connection);
        var job = await db.ConversionJobs.SingleAsync(CancellationToken.None);
        if (fault is CommitFault.Acknowledgement or CommitFault.Expired)
        {
            Assert.Equal(ConversionJobStatus.Processing, job.Status);
            Assert.Equal(2, job.AttemptCount);
            Assert.NotNull(job.LeaseToken);
        }
        else
        {
            Assert.Equal(ConversionJobStatus.Pending, job.Status);
            Assert.Equal(1, job.AttemptCount);
            Assert.Null(job.LeaseToken);
        }
    }

    [Fact]
    public async Task Table_lock_timeout_leaves_the_job_unclaimed()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(Wait);
        await using var locker = await OpenAsync(connection, deadline.Token);
        await using var locked = await locker.BeginTransactionAsync(deadline.Token);
        await using var command = new NpgsqlCommand("""LOCK TABLE "ConversionJobs" IN ACCESS EXCLUSIVE MODE""", locker, locked);
        await command.ExecuteNonQueryAsync(deadline.Token);
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var error = await Assert.ThrowsAsync<NpgsqlException>(() => Claimer(scope).TryClaimAsync(deadline.Token));
        Assert.IsType<TimeoutException>(error.InnerException);
        await locked.RollbackAsync(deadline.Token);
        await using var db = Context(connection);
        var job = await db.ConversionJobs.SingleAsync(deadline.Token);
        Assert.Equal(ConversionJobStatus.Pending, job.Status);
        Assert.Equal(0, job.AttemptCount);
    }

    [Theory]
    [InlineData("0", "3")]
    [InlineData("60", "0")]
    [InlineData("invalid", "3")]
    public void Rejects_unsafe_settings(string lease, string attempts)
    {
        using var services = Services("Host=127.0.0.1;Port=1", leaseSeconds: lease, attempts: attempts);
        using var scope = services.CreateScope();
        Assert.Throws<OptionsValidationException>(() =>
            scope.ServiceProvider.GetRequiredService<IOptions<JobClaimOptions>>().Value);
    }


    internal static ConversionJob Job(int number, int created = 0, int? due = null, int attempts = 0,
        ConversionJobStatus status = ConversionJobStatus.Pending) => new()
    {
        Id = new Guid(number, 0, 0, new byte[8]),
        CreatedAt = Origin.AddDays(created),
        NextAttemptAt = due is int days ? Origin.AddDays(days) : null,
        AttemptCount = attempts,
        Status = status,
        SourceFormat = "geojson",
        TargetFormat = "gpkg"
    };

    internal static GeoPortalDbContext Context(string connection) =>
        new(new DbContextOptionsBuilder<GeoPortalDbContext>()
            .UseNpgsql(connection, options => options.UseNetTopologySuite()).Options);

    internal static async Task<NpgsqlConnection> OpenAsync(string connection, CancellationToken token)
    {
        var db = new NpgsqlConnection(connection);
        try
        {
            await db.OpenAsync(token);
            return db;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    internal static async Task<object?> ScalarAsync(NpgsqlConnection db, string sql, CancellationToken token)
    {
        await using var command = new NpgsqlCommand(sql, db);
        return await command.ExecuteScalarAsync(token);
    }

    internal static async Task<Guid> SeedAsync(string connection, params ConversionJob[] jobs)
    {
        using var deadline = new CancellationTokenSource(Wait);
        await using var db = Context(connection);
        var upload = new UploadedFile
        {
            Project = new Project { Customer = new Customer { Name = "Synthetic", Email = "test@example.invalid" } }
        };
        db.UploadedFiles.Add(upload);
        foreach (var job in jobs)
            job.UploadedFileId = upload.Id;
        db.ConversionJobs.AddRange(jobs);
        await db.SaveChangesAsync(deadline.Token);
        return upload.Id;
    }

    private static ServiceProvider Services(string connection, IInterceptor? interceptor = null,
        string? leaseSeconds = null, string? attempts = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JobClaims:LeaseSeconds"] = leaseSeconds,
            ["JobClaims:MaximumAttempts"] = attempts
        }).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddGeoPortalDatabase(connection).AddGeoPortalJobClaims(config);
        if (interceptor is not null)
            services.AddDbContext<GeoPortalDbContext>(options => options.AddInterceptors(interceptor));
        return services.BuildServiceProvider();
    }

    private static IConversionJobClaimer Claimer(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>();

    private sealed class CommitGate : DbTransactionInterceptor
    {
        public TaskCompletionSource<int> Backend { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            Backend.SetResult(((NpgsqlConnection)transaction.Connection!).ProcessID);
            await Release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    public enum CommitFault { Rollback, Cancel, Unconfirmed, Acknowledgement, Expired }

    private sealed class FaultAtCommit(CommitFault fault, string connection, CancellationTokenSource caller)
        : DbTransactionInterceptor
    {
        public bool Injected { get; private set; }

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(
            DbTransaction transaction, TransactionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            // Simulate the exception before COMMIT goes to PostgreSQL.
            if (fault is CommitFault.Acknowledgement or CommitFault.Expired)
                return result;

            Injected = true;
            if (fault == CommitFault.Rollback)
                await transaction.RollbackAsync(cancellationToken);
            if (fault == CommitFault.Cancel)
            {
                caller.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
            }
            throw new NpgsqlException("Synthetic failure before commit acknowledgement");
        }

        public override async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            // The real COMMIT happened. Simulate a lost acknowledgement at the EF boundary.
            Injected = true;
            if (fault == CommitFault.Expired)
            {
                await using var db = await OpenAsync(connection, cancellationToken);
                await ScalarAsync(db,
                    """UPDATE "ConversionJobs" SET "LeaseExpiresAt" = clock_timestamp() - interval '1 second'""",
                    cancellationToken);
            }
            throw new NpgsqlException("Synthetic lost commit acknowledgement");
        }
    }
}
