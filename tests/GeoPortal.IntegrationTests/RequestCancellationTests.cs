using System.Data.Common;
using System.Net.Http.Json;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using static GeoPortal.IntegrationTests.ApiRequests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class RequestCancellationTests(DatabaseFixture fixture)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Aborted_read_reaches_the_async_database_query()
    {
        var fault = new CancelRead();
        await using var host = await fixture.CreateApplicationAsync(fault);
        using var client = host.CreateClient();
        using var cancellation = new CancellationTokenSource(Timeout);
        var request = client.GetAsync("/api/customers", cancellation.Token);

        Assert.True((await fault.Started.Task.WaitAsync(Timeout)).CanBeCanceled);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { using var response = await request; });
        await fault.Cancelled.Task.WaitAsync(Timeout);
    }

    [Fact]
    public async Task Aborted_project_create_reaches_save_and_leaves_no_project()
    {
        var fault = new CancelSave<Project>();
        await using var host = await fixture.CreateApplicationAsync(fault);
        using var client = host.CreateClient();
        var customer = await Post(client, "/api/customers", new { name = "Synthetic", email = "test@example.invalid" });

        using var cancellation = new CancellationTokenSource(Timeout);
        var request = client.PostAsJsonAsync("/api/projects", new { name = "Cancelled", customerId = Id(customer) },
            cancellation.Token);
        Assert.True((await fault.Started.Task.WaitAsync(Timeout)).CanBeCanceled);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { using var response = await request; });
        await fault.Cancelled.Task.WaitAsync(Timeout);
        Assert.False(await WithDatabase(host, db => db.Projects.AnyAsync()));
    }

    [Fact]
    public async Task Upload_cancelled_at_save_removes_the_placed_file_and_leaves_no_row()
    {
        var fault = new CancelSave<UploadedFile>();
        await using var host = await fixture.CreateApplicationAsync(fault);
        using var client = host.CreateClient();
        var project = await Project(client);
        await using var scope = host.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IUploadedFileService>();
        using var stream = new MemoryStream(Content);
        using var cancellation = new CancellationTokenSource(Timeout);
        var write = service.UploadAsync(project, stream, "test.geojson", stream.Length, cancellation.Token);

        Assert.Equal(cancellation.Token, await fault.Started.Task.WaitAsync(Timeout));
        Assert.Single(Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await write);
        Assert.Empty(Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories));
        Assert.False(await WithDatabase(host, db => db.UploadedFiles.AnyAsync()));
    }

    private sealed class CancellationGate
    {
        public TaskCompletionSource<CancellationToken> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task WaitAsync(CancellationToken token)
        {
            Started.SetResult(token);
            try
            {
                await Task.Delay(Timeout, token);
            }
            catch (OperationCanceledException)
            {
                Cancelled.SetResult();
                throw;
            }
            throw new TimeoutException("The request token did not cancel the operation.");
        }
    }

    private sealed class CancelRead : DbCommandInterceptor
    {
        private readonly CancellationGate _gate = new();
        public TaskCompletionSource<CancellationToken> Started => _gate.Started;
        public TaskCompletionSource Cancelled => _gate.Cancelled;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            await _gate.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class CancelSave<TEntity> : SaveChangesInterceptor where TEntity : class
    {
        private readonly CancellationGate _gate = new();
        public TaskCompletionSource<CancellationToken> Started => _gate.Started;
        public TaskCompletionSource Cancelled => _gate.Cancelled;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<TEntity>().Any(entry => entry.State == EntityState.Added))
                await _gate.WaitAsync(cancellationToken);
            return result;
        }
    }
}
