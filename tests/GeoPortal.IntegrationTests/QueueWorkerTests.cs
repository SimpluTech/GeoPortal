using System.Diagnostics;
using System.Threading.Channels;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using GeoPortal.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit.Abstractions;
using static GeoPortal.IntegrationTests.JobClaimTests;
using static GeoPortal.IntegrationTests.JobLifecycleTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class QueueWorkerTests(DatabaseFixture fixture, ITestOutputHelper output)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Two_hosts_share_one_queue_and_never_share_a_live_claim(bool twoJobs)
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, twoJobs ? [Job(1), Job(2)] : [Job(1)]);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var first = new GatedProcessor();
        var second = new GatedProcessor();
        using var a = QueueTestHost.Build(connection, first);
        using var b = QueueTestHost.Build(connection, second);
        try
        {
            await a.StartAsync(token);
            await b.StartAsync(token);
            if (twoJobs)
            {
                var claims = await Task.WhenAll(first.Entered.Task, second.Entered.Task).WaitAsync(token);
                Assert.NotEqual(claims[0].JobId, claims[1].JobId);
                Assert.NotEqual(claims[0].LeaseToken, claims[1].LeaseToken);
                output.WriteLine("Two independent Generic Hosts held different live jobs at the barrier.");
            }
            else
            {
                var winner = await Task.WhenAny(first.Entered.Task, second.Entered.Task).WaitAsync(token);
                var claim = await winner;
                await WaitForAsync(async () => (await RowAsync(connection, claim.JobId, token)).LeaseExpiresAt >
                    claim.LeaseExpiresAt, token);
                Assert.False((winner == first.Entered.Task ? second : first).Entered.Task.IsCompleted);
                Assert.Equal(1, (await RowAsync(connection, claim.JobId, token)).AttemptCount);
                output.WriteLine("One durable token across two Generic Hosts; the winner renewed while processing.");
            }
            first.Release.TrySetResult();
            second.Release.TrySetResult();
            await WaitForAsync(async () =>
            {
                var row = await RowAsync(connection, Job(1).Id, token);
                if (row.Status != ConversionJobStatus.Completed)
                    return false;
                return !twoJobs || (await RowAsync(connection, Job(2).Id, token)).Status == ConversionJobStatus.Completed;
            }, token);
        }
        finally
        {
            await a.StopAsync(CancellationToken.None);
            await b.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Lost_lease_cancels_processing_and_ignores_a_late_success()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var processor = new GatedProcessor(ignoreCancellation: true);
        using var host = QueueTestHost.Build(connection, processor);
        await host.StartAsync(token);
        try
        {
            var claim = await processor.Entered.Task.WaitAsync(token);
            await ExpireAsync(connection, claim.JobId, token);
            await processor.Cancelled.Task.WaitAsync(token);
            // The processor has observed cancellation, but deliberately remains blocked.
            Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, claim.JobId, token)).Status);
            var stop = host.StopAsync(token);
            processor.Release.TrySetResult();
            await stop;
            Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, claim.JobId, token)).Status);
            output.WriteLine("Lease loss requested cancellation; the processor's late result was ignored.");
        }
        finally
        {
            processor.Release.TrySetResult();
            await host.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Graceful_stop_requeues_only_after_processing_exits_and_claims_no_second_job()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1), Job(2));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var processor = new GatedProcessor();
        using var host = QueueTestHost.Build(connection, processor);
        await host.StartAsync(token);
        try
        {
            var claim = await processor.Entered.Task.WaitAsync(token);
            await host.StopAsync(token);
            Assert.True(processor.Cancelled.Task.IsCompleted);
            var released = await RowAsync(connection, claim.JobId, token);
            Assert.Equal(ConversionJobStatus.Pending, released.Status);
            Assert.Equal("worker_stopping", released.FailureCode);
            Assert.Null(released.LeaseToken);
            Assert.Equal(0, (await RowAsync(connection, Job(2).Id, token)).AttemptCount);
        }
        finally
        {
            await host.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Shutdown_deadline_does_not_requeue_a_non_cooperative_processor()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var processor = new GatedProcessor(ignoreCancellation: true);
        using var host = QueueTestHost.Build(connection, processor);
        await host.StartAsync(token);
        var claim = await processor.Entered.Task.WaitAsync(token);
        var worker = Assert.IsType<QueueWorker>(Assert.Single(host.Services.GetServices<IHostedService>()));
        try
        {
            await host.StopAsync(token);
            Assert.True(processor.Cancelled.Task.IsCompleted);
            Assert.False(worker.ExecuteTask!.IsCompleted);
            Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, claim.JobId, token)).Status);
        }
        finally
        {
            processor.Release.TrySetResult();
            await worker.ExecuteTask!.WaitAsync(token);
        }
        Assert.Equal(ConversionJobStatus.Processing, (await RowAsync(connection, claim.JobId, token)).Status);
    }

    [Fact]
    public async Task Disabled_worker_exits_without_touching_the_queue()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var processor = new GatedProcessor();
        using var host = QueueTestHost.Build(connection, processor, enabled: false);
        await host.StartAsync(deadline.Token);
        var service = Assert.Single(host.Services.GetServices<IHostedService>());
        await Assert.IsType<QueueWorker>(service).ExecuteTask!.WaitAsync(deadline.Token);
        Assert.False(processor.Entered.Task.IsCompleted);
        Assert.Equal(0, (await RowAsync(connection, Job(1).Id, deadline.Token)).AttemptCount);
        await host.StopAsync(deadline.Token);
    }

    [Fact]
    public async Task Abrupt_child_exit_requires_expiry_before_a_second_host_gets_a_new_token()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var token = deadline.Token;
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true };
        start.ArgumentList.Add(typeof(WorkerChild).Assembly.Location);
        start.ArgumentList.Add("--queue-child");
        using var child = Process.Start(start)!;
        try
        {
            await child.StandardInput.WriteLineAsync(connection.AsMemory(), token);
            child.StandardInput.Close();
            Assert.Equal("queue-child: committed claim observed", await child.StandardOutput.ReadLineAsync(token));
            var prior = await RowAsync(connection, Job(1).Id, token);
            Assert.Equal(ConversionJobStatus.Processing, prior.Status);
            Assert.NotNull(prior.LeaseToken);
            child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync(token);
            Assert.NotEqual(0, child.ExitCode);
            // A renewal could have committed between the first read and process termination.
            prior = await RowAsync(connection, prior.Id, token);
            output.WriteLine($"Test child killed without disposal, exit {child.ExitCode}; durable attempt {prior.AttemptCount}.");

            await using var services = Services(connection);
            await using var scope = services.CreateAsyncScope();
            var jobs = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
            var claimer = scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>();
            Assert.Null(await claimer.TryClaimAsync(token));
            Assert.Equal(0, (await jobs.RecoverAsync(token)).Count);
            await using var db = await OpenAsync(connection, token);
            await WaitForAsync(async () => (DateTime)(await ScalarAsync(db, "SELECT clock_timestamp()", token))! >=
                prior.LeaseExpiresAt, token);
            Assert.Equal(1, (await jobs.RecoverAsync(token)).Count);
            Assert.Equal(ConversionJobStatus.Pending, (await RowAsync(connection, prior.Id, token)).Status);

            var successor = new GatedProcessor();
            using var host = QueueTestHost.Build(connection, successor);
            await host.StartAsync(token);
            try
            {
                var next = await successor.Entered.Task.WaitAsync(token);
                Assert.NotEqual(prior.LeaseToken, next.LeaseToken);
                Assert.Equal(2, next.AttemptCount);
                Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.RenewAsync(Owner(prior), token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.CompleteSyntheticAsync(Owner(prior), token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.FailAsync(Owner(prior), "stale", token));
                Assert.Equal(JobTransitionOutcome.LostOwnership, await jobs.RetryAsync(Owner(prior), "stale", token));
                output.WriteLine("No early reclaim; expired row requeued; new token acquired; all four old-token operations fenced.");
            }
            finally
            {
                await host.StopAsync(CancellationToken.None);
            }
        }
        finally
        {
            if (!child.HasExited)
                child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public async Task Pause_and_restart_of_test_database_cancel_attempt_and_allow_reconnect()
    {
        await using var restartFixture = new DatabaseFixture(stablePort: true);
        await restartFixture.InitializeAsync();
        var connection = await restartFixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(70));
        var token = deadline.Token;
        var processor = new GatedProcessor(autoCompleteSubsequent: true);
        using var logs = new BackoffLog();
        using var host = QueueTestHost.Build(connection, processor, logging: builder => builder.AddProvider(logs));
        await host.StartAsync(token);
        try
        {
            await processor.Entered.Task.WaitAsync(token);
            var before = await ServerStartAsync(connection, token);
            await restartFixture.PauseAsync();
            try
            {
                await processor.Cancelled.Task.WaitAsync(token);
                Assert.Equal(100, await logs.Delays.Reader.ReadAsync(token));
                Assert.Equal(200, await logs.Delays.Reader.ReadAsync(token));
                output.WriteLine("Actual container pause cancelled the active processor; observed bounded backoff delays 100 and 200 ms.");
            }
            finally
            {
                await restartFixture.ResumeAsync();
            }
            await restartFixture.RestartAsync(token);
            // Purge only the pool associated with this case database.
            using (var pool = new NpgsqlConnection(connection))
                NpgsqlConnection.ClearPool(pool);
            var probeConnection = new NpgsqlConnectionStringBuilder(connection) { Pooling = false }.ConnectionString;
            await WaitForAsync(async () =>
            {
                try
                {
                    return await ServerStartAsync(probeConnection, token) > before;
                }
                catch (NpgsqlException)
                {
                    return false; // Docker readiness precedes host-port readiness on some hosts.
                }
            }, token);
            await SeedAsync(probeConnection, Job(2));
            var reconnected = await processor.NextClaims.Reader.ReadAsync(token);
            if (reconnected.JobId == Job(1).Id)
                reconnected = await processor.NextClaims.Reader.ReadAsync(token);
            Assert.Equal(Job(2).Id, reconnected.JobId);
            processor.Release.TrySetResult();
            await WaitForAsync(async () => (await RowAsync(probeConnection, Job(2).Id, token)).Status ==
                ConversionJobStatus.Completed, token);
            output.WriteLine("PostgreSQL postmaster timestamp changed; same Worker acquired and completed work after reconnect.");
        }
        finally
        {
            processor.Release.TrySetResult();
            await host.StopAsync(CancellationToken.None);
        }
    }

    private static async Task<DateTime> ServerStartAsync(string connection, CancellationToken token)
    {
        await using var db = await OpenAsync(connection, token);
        return (DateTime)(await ScalarAsync(db, "SELECT pg_postmaster_start_time()", token))!;
    }

    private static async Task WaitForAsync(Func<Task<bool>> condition, CancellationToken token)
    {
        while (!await condition())
            await Task.Delay(50, token);
    }

    private sealed class GatedProcessor(bool ignoreCancellation = false, bool autoCompleteSubsequent = false) : ISyntheticConversionJobProcessor
    {
        public TaskCompletionSource<ConversionJobClaim> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Channel<ConversionJobClaim> NextClaims { get; } = Channel.CreateUnbounded<ConversionJobClaim>();

        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            using var registration = cancellationToken.Register(() => Cancelled.TrySetResult());
            if (!Entered.TrySetResult(claim))
            {
                NextClaims.Writer.TryWrite(claim);
                if (autoCompleteSubsequent)
                    return new(ProcessingOutcome.Completed);
            }
            try
            {
                await Release.Task.WaitAsync(ignoreCancellation ? CancellationToken.None : cancellationToken);
                return new(ProcessingOutcome.Completed);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Cancelled.TrySetResult();
                throw;
            }
        }
    }

    private sealed class BackoffLog : ILoggerProvider, ILogger
    {
        public Channel<int> Delays { get; } = Channel.CreateUnbounded<int>();
        public ILogger CreateLogger(string categoryName) => this;
        public void Dispose() => Delays.Writer.TryComplete();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (state is IEnumerable<KeyValuePair<string, object?>> fields)
                foreach (var pair in fields)
                    if (pair.Key == "DelayMs" && pair.Value is int delay)
                        Delays.Writer.TryWrite(delay);
        }
    }
}
