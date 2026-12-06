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
using Npgsql;
using static GeoPortal.IntegrationTests.JobClaimTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class JobLifecycleTests(DatabaseFixture fixture)
{
    internal static ServiceProvider Services(string connection, IInterceptor? interceptor = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JobClaims:FirstRetryMilliseconds"] = "500",
            ["JobClaims:LaterRetryMilliseconds"] = "1000",
            ["JobClaims:RetryJitterMilliseconds"] = "200",
            ["JobClaims:RecoveryBatchSize"] = "2"
        }).Build();
        var services = new ServiceCollection().AddLogging();
        services.AddGeoPortalDatabase(connection).AddGeoPortalJobClaims(config);
        if (interceptor is not null)
            services.AddDbContext<GeoPortalDbContext>(options => options.AddInterceptors(interceptor));
        return services.BuildServiceProvider();
    }

    internal static async Task<ConversionJob> RowAsync(string connection, Guid id, CancellationToken token)
    {
        await using var db = Context(connection);
        return await db.ConversionJobs.AsNoTracking().SingleAsync(row => row.Id == id, token);
    }

    internal static async Task ExpireAsync(string connection, Guid id, CancellationToken token)
    {
        await using var db = Context(connection);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "ConversionJobs" SET "LeaseExpiresAt" = clock_timestamp() - interval '1 second' WHERE "Id" = {id}""", token);
    }

    [Fact]
    public async Task Renewal_checks_live_ownership_and_cannot_revive_expiry_or_terminal_rows()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var live = Owned(1);
        var expired = Owned(2);
        var terminal = Owned(3);
        terminal.Status = ConversionJobStatus.Completed;
        await SeedAsync(connection, live, expired, terminal);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        await ExpireAsync(connection, expired.Id, token);
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();

        Assert.Equal(JobTransitionOutcome.Applied, await jobs.RenewAsync(Owner(live), token));
        var persisted = await RowAsync(connection, live.Id, token);
        Assert.True(persisted.LeaseExpiresAt > live.LeaseExpiresAt);
        Assert.Equal(1, persisted.AttemptCount);
        Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.RenewAsync(new(live.Id, Guid.NewGuid()), token));
        Assert.Equal(JobTransitionOutcome.Expired, await jobs.RenewAsync(Owner(expired), token));
        Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.RenewAsync(Owner(terminal), token));
        Assert.Equal(JobTransitionOutcome.Expired, await jobs.CompleteSyntheticAsync(Owner(expired), token));
    }

    [Theory]
    [InlineData("complete", ConversionJobStatus.Completed)]
    [InlineData("fail", ConversionJobStatus.Failed)]
    [InlineData("retry", ConversionJobStatus.Pending)]
    public async Task Transitions_are_fenced_and_preserve_attempt_and_public_fields(string operation, ConversionJobStatus expected)
    {
        var connection = await fixture.CreateDatabaseAsync();
        var active = Owned(1);
        active.Id = Guid.Parse("00000001-0000-0000-0000-0000000000c8");
        await SeedAsync(connection, active);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        Task<JobTransitionOutcome> Change(JobOwnership owner) => operation switch
        {
            "complete" => jobs.CompleteSyntheticAsync(owner, token),
            "fail" => jobs.FailAsync(owner, "bad_input", token),
            _ => jobs.RetryAsync(owner, "temporary", token)
        };

        Assert.Equal(JobTransitionOutcome.LostOwnership, await Change(new(active.Id, Guid.NewGuid())));
        Assert.Equal(JobTransitionOutcome.Applied, await Change(Owner(active)));
        var row = await RowAsync(connection, active.Id, token);
        Assert.Equal(expected, row.Status);
        Assert.Equal(active.AttemptCount, row.AttemptCount);
        Assert.Null(row.LeaseToken);
        Assert.Null(row.LeaseExpiresAt);
        Assert.Null(row.OutputFilePath);
        Assert.Null(row.ErrorMessage);
        Assert.Equal(expected == ConversionJobStatus.Pending, row.FinishedAt is null);
        if (expected == ConversionJobStatus.Pending)
            Assert.Equal(700, (row.NextAttemptAt!.Value - row.UpdatedAt!.Value).TotalMilliseconds);
        else
            Assert.Null(row.NextAttemptAt);
        Assert.Equal(JobTransitionOutcome.LostOwnership, await Change(Owner(active)));
        Assert.Equal(row.Status, (await RowAsync(connection, active.Id, token)).Status);
    }

    [Fact]
    public async Task Recovery_preserves_legacy_and_live_rows_and_exhausts_the_last_attempt()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var first = Owned(1);
        var exhausted = Owned(2, 3);
        var live = Owned(3);
        var legacy = Job(4, status: ConversionJobStatus.Processing);
        await SeedAsync(connection, first, exhausted, live, legacy);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        await ExpireAsync(connection, first.Id, token);
        await ExpireAsync(connection, exhausted.Id, token);
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        var result = await jobs.RecoverAsync(token);
        Assert.Equal(new JobRecoveryResult(JobTransitionOutcome.Applied, 2), result);
        var retry = await RowAsync(connection, first.Id, token);
        Assert.Equal(ConversionJobStatus.Pending, retry.Status);
        Assert.Equal("lease_expired", retry.FailureCode);
        Assert.Equal(1, retry.AttemptCount);
        Assert.InRange((retry.NextAttemptAt!.Value - retry.UpdatedAt!.Value).TotalMilliseconds, 500, 700);
        var failed = await RowAsync(connection, exhausted.Id, token);
        Assert.Equal(ConversionJobStatus.Failed, failed.Status);
        Assert.Equal("attempts_exhausted", failed.FailureCode);
        Assert.Equal(3, failed.AttemptCount);
        Assert.NotNull(failed.FinishedAt);
        Assert.Equal(live.LeaseToken, (await RowAsync(connection, live.Id, token)).LeaseToken);
        Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, legacy.Id, token)).Status);
        Assert.Equal(0, (await jobs.RecoverAsync(token)).Count);

        await using var db = Context(connection);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "ConversionJobs" SET "NextAttemptAt" = clock_timestamp() WHERE "Id" = {first.Id}""", token);
        var claim = await scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>().TryClaimAsync(token);
        Assert.Equal(2, claim!.AttemptCount);
        Assert.NotEqual(first.LeaseToken, claim.LeaseToken);
        Assert.Equal(JobTransitionOutcome.Applied, await jobs.RetryAsync(new(claim.JobId, claim.LeaseToken), "temporary", token));
        var later = await RowAsync(connection, first.Id, token);
        Assert.InRange((later.NextAttemptAt!.Value - later.UpdatedAt!.Value).TotalMilliseconds, 1000, 1200);
        Assert.Equal(2, later.AttemptCount);
    }

    [Fact]
    public async Task Concurrent_sweeps_skip_locked_batches_and_old_owner_cannot_renew()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var rows = Enumerable.Range(1, 4).Select(i => Owned(i)).ToArray();
        await SeedAsync(connection, rows);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var token = deadline.Token;
        foreach (var row in rows)
            await ExpireAsync(connection, row.Id, token);
        var barrier = new CommitBarrier();
        await using var firstServices = Services(connection, barrier);
        await using var secondServices = Services(connection);
        await using var firstScope = firstServices.CreateAsyncScope();
        await using var secondScope = secondServices.CreateAsyncScope();
        var first = firstScope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>().RecoverAsync(token);
        var other = secondScope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        try
        {
            await barrier.Entered.Task.WaitAsync(token);
            Assert.Equal(2, (await other.RecoverAsync(token)).Count);
        }
        finally
        {
            barrier.Release.TrySetResult();
        }
        Assert.Equal(2, (await first).Count);
        Assert.Equal(JobTransitionOutcome.LostOwnership, await other.RenewAsync(Owner(rows[0]), token));
        foreach (var original in rows)
        {
            var recovered = await RowAsync(connection, original.Id, token);
            Assert.Equal(ConversionJobStatus.Pending, recovered.Status);
            Assert.Equal(1, recovered.AttemptCount);
            Assert.Null(recovered.LeaseToken);
        }
    }

    [Fact]
    public async Task Renewal_holding_the_row_lock_cannot_be_recovered_by_a_concurrent_sweep()
    {
        var connection = await fixture.CreateDatabaseAsync();
        var active = Owned(1);
        await SeedAsync(connection, active);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var barrier = new CommitBarrier();
        await using var first = Services(connection, barrier);
        await using var second = Services(connection);
        await using var firstScope = first.CreateAsyncScope();
        await using var secondScope = second.CreateAsyncScope();
        await using var probe = await OpenAsync(connection, deadline.Token);
        var oldExpiry = (DateTime)(await ScalarAsync(probe,
            """UPDATE "ConversionJobs" SET "LeaseExpiresAt" = clock_timestamp() + interval '2 seconds' RETURNING "LeaseExpiresAt" """,
            deadline.Token))!;
        var renew = firstScope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>().RenewAsync(Owner(active), deadline.Token);
        try
        {
            await barrier.Entered.Task.WaitAsync(deadline.Token);
            while ((DateTime)(await ScalarAsync(probe, "SELECT clock_timestamp()", deadline.Token))! < oldExpiry)
                await Task.Delay(25, deadline.Token);
            Assert.Equal(0, (await secondScope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>()
                .RecoverAsync(deadline.Token)).Count);
        }
        finally
        {
            barrier.Release.TrySetResult();
        }
        Assert.Equal(JobTransitionOutcome.Applied, await renew);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Lost_acknowledgement_is_reconciled_only_when_exact_durable_transition_matches(bool commit)
    {
        var connection = await fixture.CreateDatabaseAsync();
        var active = Owned(1);
        await SeedAsync(connection, active);
        var interceptor = new CommitFault(commit);
        await using var services = Services(connection, interceptor);
        await using var scope = services.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        Assert.Equal(commit ? JobTransitionOutcome.Applied : JobTransitionOutcome.Unconfirmed,
            await jobs.CompleteSyntheticAsync(Owner(active), deadline.Token));
        Assert.True(interceptor.Tripped);
        var row = await RowAsync(connection, active.Id, deadline.Token);
        Assert.Equal(commit ? ConversionJobStatus.Completed : ConversionJobStatus.Processing, row.Status);
    }

    internal static JobOwnership Owner(ConversionJob row) => new(row.Id, row.LeaseToken!.Value);

    private static ConversionJob Owned(int id, int attempt = 1)
    {
        var row = Job(id, attempts: attempt, status: ConversionJobStatus.Processing);
        row.LeaseToken = Guid.NewGuid();
        row.LeaseExpiresAt = DateTime.UtcNow.AddSeconds(40);
        return row;
    }

    private sealed class CommitBarrier : DbTransactionInterceptor
    {
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            Entered.TrySetResult();
            await Release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class CommitFault(bool commit) : DbTransactionInterceptor
    {
        public bool Tripped { get; private set; }

        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (!commit)
            {
                Tripped = true;
                throw new NpgsqlException("Synthetic failure before COMMIT");
            }
            return ValueTask.FromResult(result);
        }

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            Tripped = true;
            throw new NpgsqlException("Synthetic acknowledgement loss after real COMMIT");
        }
    }
}
