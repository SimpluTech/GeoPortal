using System.Data.Common;
using System.Net;
using GeoPortal.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using static GeoPortal.IntegrationTests.ApiRequests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class UploadRecoveryTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Storage_failure_before_placement_returns_redacted_problem_and_writes_no_metadata()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var obstruction = Path.Combine(host.StorageRoot, "v1");
        await File.WriteAllTextAsync(obstruction, "Synthetic obstacle");
        var problem = await Upload(client, projectId.ToString(), status: HttpStatusCode.InternalServerError);

        VerifyRedaction(problem.GetRawText(), host.StorageRoot);
        Assert.Equal(["v1"], Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories).Select(Path.GetFileName));
        Assert.Equal(0, await WithDatabase(host, db => db.UploadedFiles.CountAsync()));
    }

    [Fact]
    public async Task Confirmed_precommit_failure_compensates_after_physical_placement()
    {
        var fault = new BeforeSaveFailure();
        await using var host = await fixture.CreateApplicationAsync(fault);
        fault.Root = host.StorageRoot;
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var problem = await Upload(client, projectId.ToString(), status: HttpStatusCode.ServiceUnavailable);

        Assert.True(fault.FileWasPlaced);
        VerifyRedaction(problem.GetRawText(), host.StorageRoot);
        Assert.Empty(Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories));
        Assert.Equal(0, await WithDatabase(host, db => db.UploadedFiles.CountAsync()));
    }

    [Fact]
    public async Task Exception_reported_after_real_commit_retains_the_referenced_file()
    {
        await using var host = await fixture.CreateApplicationAsync(new AfterCommitFailure());
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var problem = await Upload(client, projectId.ToString(), status: HttpStatusCode.ServiceUnavailable);

        VerifyRedaction(problem.GetRawText(), host.StorageRoot);
        var row = await WithDatabase(host, db => db.UploadedFiles.SingleAsync());
        Assert.Equal(Content, await File.ReadAllBytesAsync(Path.Combine(host.StorageRoot, row.FilePath)));
        Assert.Single(Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Same_test_host_recovers_after_its_own_postgres_container_resumes()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = await Project(client);
        await fixture.PauseAsync();
        try
        {
            var failure = await Get(client, $"/api/projects/{projectId}", HttpStatusCode.ServiceUnavailable);
            VerifyRedaction(failure.GetRawText(), host.StorageRoot);
        }
        finally
        {
            await fixture.ResumeAsync();
        }

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        while (true)
        {
            using var response = await client.GetAsync($"/api/projects/{projectId}", deadline.Token);
            if (response.IsSuccessStatusCode)
            {
                Assert.Equal(projectId, Id(await Read(response, HttpStatusCode.OK)));
                break;
            }

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
            await Task.Delay(TimeSpan.FromMilliseconds(150), deadline.Token);
        }
    }

    private void VerifyRedaction(string response, string storageRoot)
    {
        Assert.False(response.Contains(storageRoot, StringComparison.Ordinal), "ProblemDetails revealed a physical path.");
        Assert.False(response.Contains(fixture.Password, StringComparison.Ordinal), "ProblemDetails revealed a test credential.");
        Assert.DoesNotContain("synthetic internal fault", response);
        Assert.DoesNotContain("stackTrace", response, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("NpgsqlException", response);
    }

    private sealed class BeforeSaveFailure : SaveChangesInterceptor
    {
        public string Root { get; set; } = string.Empty;
        public bool FileWasPlaced { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var upload = eventData.Context!.ChangeTracker.Entries<UploadedFile>().SingleOrDefault();
            if (upload?.State == EntityState.Added)
            {
                FileWasPlaced = File.Exists(Path.Combine(Root, upload.Entity.FilePath));
                throw new NpgsqlException("synthetic internal fault", new IOException());
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    private sealed class AfterCommitFailure : DbTransactionInterceptor
    {
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<UploadedFile>().Any())
                throw new NpgsqlException("synthetic internal fault", new IOException());

            return base.TransactionCommittedAsync(transaction, eventData, cancellationToken);
        }
    }
}
