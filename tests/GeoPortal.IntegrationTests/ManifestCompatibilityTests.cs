using System.Data.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Storage;
using GeoPortal.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit.Abstractions;
using static GeoPortal.IntegrationTests.ApiRequests;
using static GeoPortal.IntegrationTests.JobClaimTests;
using static GeoPortal.IntegrationTests.JobLifecycleTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ManifestCompatibilityTests(DatabaseFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task Released_http_contract_observes_real_worker_and_keeps_internal_fields_private()
    {
        var connection = await fixture.CreateDatabaseAsync();
        await using var api = new TestApplication(connection, null);
        using var client = api.CreateClient();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        var customer = await Post(client, "/api/customers", new { name = "Synthetic", email = "m25@example.invalid" });
        var project = await Post(client, "/api/projects", new { name = "Walkthrough", customerId = Id(customer) });
        Assert.Equal(Id(customer), Id(await Get(client, $"/api/customers/{Id(customer)}")));
        Assert.Equal(Id(project), Id(await Get(client, $"/api/projects/{Id(project)}")));
        var upload = await Upload(client, Id(project).ToString());

        await Post(client, "/api/conversion-jobs", new { uploadedFileId = Guid.NewGuid(), targetFormat = "gpkg" },
            HttpStatusCode.NotFound);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = Id(upload), targetFormat = "../invalid" },
            HttpStatusCode.BadRequest);
        var response = await client.PostAsJsonAsync("/api/conversion-jobs",
            new { uploadedFileId = Id(upload), targetFormat = "gpkg" }, token);
        var location = response.Headers.Location;
        var job = await Read(response, HttpStatusCode.Created);
        var jobId = Id(job);
        Assert.Equal(new Uri(client.BaseAddress!, $"/api/conversion-jobs/{jobId}"), location);
        AssertStatus(job, ConversionJobStatus.Pending);
        AssertStatus(await Get(client, location!.AbsolutePath), ConversionJobStatus.Pending);
        using var patch = new HttpRequestMessage(HttpMethod.Patch, $"{location.AbsolutePath}/status");
        var retired = await Read(await client.SendAsync(patch, token), HttpStatusCode.Gone);
        Assert.Equal("Public job status mutation is retired. Jobs remain pending until background processing is available.",
            retired.GetProperty("detail").GetString());

        var gate = new PublicationGate();
        using var worker = ManifestTestHost.Build(connection, api.StorageRoot, decorate: processor =>
            new PausedProcessor(processor, gate));
        await worker.StartAsync(token);
        try
        {
            await gate.Placed.Task.WaitAsync(token);
            AssertStatus(await Get(client, location.AbsolutePath), ConversionJobStatus.Processing);
            Assert.Null((await RowAsync(connection, jobId, token)).OutputFilePath);
            gate.Release.TrySetResult();
            var row = await AwaitStatusAsync(connection, jobId, ConversionJobStatus.Completed, token);
            Assert.NotNull(row.OutputFilePath);
            AssertStatus(await Get(client, location.AbsolutePath), ConversionJobStatus.Completed);
            Assert.True(File.Exists(Path.Combine(api.StorageRoot, row.OutputFilePath)));

            await worker.StopAsync(token);
            var doomedUpload = await Upload(client, Id(project).ToString());
            var failJob = await Post(client, "/api/conversion-jobs", new { uploadedFileId = Id(doomedUpload), targetFormat = "gpkg" });
            var doomedInput = Path.Combine(api.StorageRoot, doomedUpload.GetProperty("filePath").GetString()!);
            File.Delete(doomedInput);
            await Post(client, "/api/conversion-jobs", new { uploadedFileId = Id(doomedUpload), targetFormat = "gpkg" },
                HttpStatusCode.Conflict);
            using var successor = ManifestTestHost.Build(connection, api.StorageRoot);
            await successor.StartAsync(token);
            try
            {
                var failed = await AwaitStatusAsync(connection, Id(failJob), ConversionJobStatus.Failed, token);
                Assert.Equal("missing_input", failed.FailureCode);
                AssertStatus(await Get(client, $"/api/conversion-jobs/{failed.Id}"), ConversionJobStatus.Failed);
            }
            finally { await successor.StopAsync(CancellationToken.None); }
        }
        finally
        {
            gate.Release.TrySetResult();
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Non_synthetic_success_requires_the_current_attempt_output(bool wrongOwner)
    {
        var connection = await fixture.CreateDatabaseAsync();
        await SeedAsync(connection, Job(1));
        using var root = new ManifestTestDirectory(Directory.CreateTempSubdirectory("m25-"));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        using var host = ManifestTestHost.Build(connection, root.Path, decorate: _ => new InvalidSuccess(wrongOwner));
        await host.StartAsync(deadline.Token);
        try
        {
            var row = await AwaitStatusAsync(connection, Job(1).Id, ConversionJobStatus.Failed, deadline.Token);
            Assert.Equal("invalid_manifest_output", row.FailureCode);
            Assert.Null(row.OutputFilePath);
        }
        finally { await host.StopAsync(CancellationToken.None); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Linux_special_inputs_are_rejected_and_lease_uses_server_time(bool fifo)
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var root = new ManifestTestDirectory(Directory.CreateTempSubdirectory("m25-"));
        var upload = await SeedAsync(connection, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var capture = new InputSql();
        await using var db = new GeoPortalDbContext(new DbContextOptionsBuilder<GeoPortalDbContext>()
            .UseNpgsql(connection, opt => opt.UseNetTopologySuite()).AddInterceptors(capture).Options);
        var input = await db.UploadedFiles.SingleAsync(row => row.Id == upload, token);
        input.StoredFileName = $"{Guid.NewGuid():N}.geojson";
        input.FilePath = $"v1/{input.ProjectId:N}/{input.StoredFileName}";
        input.FileSizeBytes = 1;
        await db.SaveChangesAsync(token);
        var path = Path.Combine(root.Path, input.FilePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var socket = fifo ? null : new System.Net.Sockets.Socket(
            System.Net.Sockets.AddressFamily.Unix, System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Unspecified);
        if (fifo)
        {
            var start = new ProcessStartInfo("mkfifo") { UseShellExecute = false };
            start.ArgumentList.Add(path);
            using var process = Process.Start(start)!;
            await process.WaitForExitAsync(token);
            Assert.Equal(0, process.ExitCode);
        }
        else
            socket!.Bind(new System.Net.Sockets.UnixDomainSocketEndPoint(path));

        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        var claim = await scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>().TryClaimAsync(token);
        Assert.NotNull(claim);
        var storage = new LocalManagedJobStorage(db,
            Microsoft.Extensions.Options.Options.Create(new GeoPortal.Application.Options.StorageOptions { UploadRootPath = root.Path }),
            new DevelopmentManifestOptions(), Microsoft.Extensions.Logging.Abstractions.NullLogger<LocalManagedJobStorage>.Instance);
        // Bound the test even if a future implementation opens a FIFO in blocking mode.
        var attempt = Task.Run(() => storage.OpenAsync(claim, token), token);
        var failure = await Record.ExceptionAsync(() => attempt.WaitAsync(TimeSpan.FromSeconds(5), token));
        if (failure is TimeoutException && fifo)
        {
            // Release a blocked open without waiting for a peer. Cleanup is bounded as well.
            using var unblock = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
            await Record.ExceptionAsync(() => attempt.WaitAsync(TimeSpan.FromSeconds(2)));
        }
        var error = Assert.IsType<JobStorageException>(failure);
        Assert.Equal("invalid_managed_key", error.Code);
        Assert.False(error.Retryable);
        Assert.Contains("\"LeaseExpiresAt\" > now()", capture.Sql, StringComparison.OrdinalIgnoreCase);
        output.WriteLine("Captured input ownership SQL:\n" + capture.Sql);
    }

    [Fact]
    public void Activation_is_heartbeat_by_default_and_rejects_non_development_or_unacknowledged_runs()
    {
        var builder = ManifestTestHost.Configure("Host=localhost;Port=6543;Database=geoportal_test_config", "/tmp/m25");
        builder.Configuration["DevelopmentManifest:Enabled"] = null;
        Assert.False(builder.AddDevelopmentManifestWorker());
        Assert.DoesNotContain(builder.Services, descriptor => descriptor.ServiceType == typeof(IConversionJobProcessor));
        builder.Configuration["DevelopmentManifest:Enabled"] = "true";
        builder.Environment.EnvironmentName = Environments.Production;
        Assert.Throws<InvalidOperationException>(() => builder.AddDevelopmentManifestWorker());
        builder.Environment.EnvironmentName = Environments.Development;
        builder.Configuration["DevelopmentManifest:AcknowledgeSyntheticData"] = "false";
        Assert.Throws<InvalidOperationException>(() => builder.AddDevelopmentManifestWorker());
    }

    private static void AssertStatus(JsonElement body, ConversionJobStatus status)
    {
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("outputFilePath").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("errorMessage").ValueKind);
        Assert.False(body.TryGetProperty("failureCode", out _));
        Assert.False(body.TryGetProperty("leaseToken", out _));
    }

    private static async Task<GeoPortal.Domain.Entities.ConversionJob> AwaitStatusAsync(
        string connection, Guid job, ConversionJobStatus status, CancellationToken token)
    {
        while (true)
        {
            var row = await RowAsync(connection, job, token);
            if (row.Status == status)
                return row;
            await Task.Delay(50, token);
        }
    }

    private sealed class InputSql : DbCommandInterceptor
    {
        public string Sql { get; private set; } = "";
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("\"LeaseExpiresAt\""))
                Sql = command.CommandText;
            return ValueTask.FromResult(result);
        }
    }

    private sealed class PublicationGate
    {
        public TaskCompletionSource Placed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class PausedProcessor(IConversionJobProcessor processor, PublicationGate gate) : IConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            var result = await processor.ProcessAsync(claim, cancellationToken);
            gate.Placed.TrySetResult();
            await gate.Release.Task.WaitAsync(cancellationToken);
            return result;
        }
    }

    private sealed class InvalidSuccess(bool wrongOwner) : IConversionJobProcessor
    {
        public Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken) =>
            Task.FromResult(new ProcessingResult(ProcessingOutcome.Completed,
                Output: wrongOwner ? new PrivateJobOutput(new(claim.JobId, Guid.NewGuid())) : null));
    }
}

internal sealed class ManifestTestDirectory(DirectoryInfo directory) : IDisposable
{
    public string Path => directory.FullName;
    public void Dispose() => directory.Delete(recursive: true);
}
