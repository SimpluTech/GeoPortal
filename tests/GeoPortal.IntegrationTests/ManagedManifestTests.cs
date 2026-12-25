using System.Data.Common;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Storage;
using GeoPortal.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit.Abstractions;
using static GeoPortal.IntegrationTests.JobClaimTests;
using static GeoPortal.IntegrationTests.JobLifecycleTests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ManagedManifestTests(DatabaseFixture fixture, ITestOutputHelper output)
{
    private static readonly byte[] Bytes = "synthetic manifest input\n"u8.ToArray();

    [Fact]
    public void Activation_requires_acknowledgement_and_rejects_development_database()
    {
        var builder = ManifestTestHost.Configure("Host=localhost;Port=5435;Database=geoportal", Path.GetTempPath());
        builder.Configuration["DevelopmentManifest:Enabled"] = "false";
        Assert.False(builder.AddDevelopmentManifestWorker());
        builder.Configuration["DevelopmentManifest:Enabled"] = "true";
        builder.Configuration["DevelopmentManifest:AcknowledgeSyntheticData"] = "false";
        Assert.Contains("explicit synthetic-data", Assert.Throws<InvalidOperationException>(
            () => builder.AddDevelopmentManifestWorker()).Message);
        builder.Configuration["DevelopmentManifest:AcknowledgeSyntheticData"] = "true";
        Assert.Contains("isolated loopback", Assert.Throws<InvalidOperationException>(
            () => builder.AddDevelopmentManifestWorker()).Message);
    }

    [Theory]
    [InlineData("valid", null)]
    [InlineData("wrong_project", "invalid_managed_key")]
    [InlineData("legacy", "legacy_input_metadata")]
    [InlineData("traversal", "invalid_managed_key")]
    [InlineData("symlink", "invalid_managed_key")]
    [InlineData("missing_leaf", "missing_input")]
    [InlineData("missing_root", "storage_unavailable")]
    [InlineData("wrong_size", "input_size_mismatch")]
    [InlineData("limit", "input_limit_exceeded")]
    public async Task Managed_input_is_checked_at_open(string situation, string? code)
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        var input = await SeedInputAsync(connection, files.Path, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        await using var db = Context(connection);
        var metadata = await db.UploadedFiles.SingleAsync(token);
        switch (situation)
        {
            case "wrong_project": metadata.FilePath = $"v1/{Guid.NewGuid():N}/{metadata.StoredFileName}"; break;
            case "legacy": metadata.FilePath = "/synthetic/legacy.geojson"; break;
            case "traversal": metadata.FilePath = "v1/../outside.geojson"; break;
            case "symlink":
                File.Delete(input);
                var target = Path.Combine(files.Path, "other");
                await File.WriteAllBytesAsync(target, Bytes, token);
                File.CreateSymbolicLink(input, target);
                break;
            case "missing_leaf": File.Delete(input); break;
            case "missing_root": Directory.Delete(files.Path, recursive: true); break;
            case "wrong_size": await File.WriteAllBytesAsync(input, [1], token); break;
        }
        await db.SaveChangesAsync(token);
        var claim = await ClaimAsync(connection, token);
        var storage = Storage(db, files.Path, situation == "limit" ? 1 : 1000);
        if (code is not null)
        {
            var error = await Assert.ThrowsAsync<JobStorageException>(() => storage.OpenAsync(claim, token));
            Assert.Equal(code, error.Code);
            Assert.Equal(situation == "missing_root", error.Retryable);
            return;
        }
        await using var opened = await storage.OpenAsync(claim, token);
        using var actual = new MemoryStream();
        await opened.Stream.CopyToAsync(actual, token);
        Assert.Equal(Bytes, actual.ToArray());
        Assert.Equal(Bytes.Length, opened.ExpectedBytes);
    }

    [Fact]
    public async Task Private_placement_never_overwrites_and_cleans_its_partial_on_failure()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        await using var db = Context(connection);
        var storage = Storage(db, files.Path);
        var owner = new JobOwnership(Guid.NewGuid(), Guid.NewGuid());
        var result = await storage.PlaceAsync(owner, "{}"u8.ToArray(), CancellationToken.None);
        var path = Path.Combine(files.Path, result.Key);
        var exception = await Assert.ThrowsAsync<JobStorageException>(
            () => storage.PlaceAsync(owner, "[1]"u8.ToArray(), CancellationToken.None));
        Assert.Equal("output_placement_failed", exception.Code);
        Assert.Equal("{}", await File.ReadAllTextAsync(path));
        Assert.Single(Directory.EnumerateFiles(files.Path, "*", SearchOption.AllDirectories));

        var rejected = new JobOwnership(Guid.NewGuid(), Guid.NewGuid());
        Directory.CreateDirectory(Path.Combine(files.Path, new PrivateJobOutput(rejected).Key));
        await Assert.ThrowsAsync<JobStorageException>(() =>
            storage.PlaceAsync(rejected, "{}"u8.ToArray(), CancellationToken.None));
        Assert.Empty(Directory.EnumerateFiles(files.Path, "*.partial", SearchOption.AllDirectories));
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            storage.PlaceAsync(rejected, "{}"u8.ToArray(), cancelled.Token));
        Assert.Equal("{}", await File.ReadAllTextAsync(path));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Ambiguous_completion_retains_bytes_and_requires_the_exact_committed_pointer(bool committed, bool alterPointer)
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        var input = await SeedInputAsync(connection, files.Path, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var token = deadline.Token;
        var claim = await ClaimAsync(connection, token);
        await using var db = Context(connection);
        var storage = Storage(db, files.Path);
        var processor = new DevelopmentManifestProcessor(storage, storage, new DevelopmentManifestOptions());
        var result = await processor.ProcessAsync(claim, token);
        Assert.Equal(ProcessingOutcome.Completed, result.Outcome);
        Assert.NotNull(result.Output);
        var owner = new JobOwnership(claim.JobId, claim.LeaseToken);
        await using var services = Services(connection, new CommitFault(committed, alterPointer, connection));
        await using var scope = services.CreateAsyncScope();
        var lifecycle = scope.ServiceProvider.GetRequiredService<IConversionJobLifecycle>();
        var transition = await lifecycle.CompleteAsync(owner, token, result.Output);
        Assert.Equal(committed && !alterPointer ? JobTransitionOutcome.Applied : JobTransitionOutcome.Unconfirmed, transition);
        var row = await RowAsync(connection, claim.JobId, token);
        Assert.Equal(committed ? ConversionJobStatus.Completed : ConversionJobStatus.Processing, row.Status);
        Assert.Equal(alterPointer ? "synthetic/different-pointer" : committed ? result.Output.Key : null, row.OutputFilePath);
        await AssertManifestAsync(files.Path, result.Output, claim, token);
        Assert.Equal(Bytes, await File.ReadAllBytesAsync(input, token));
    }

    [Fact]
    public async Task Worker_publishes_a_manifest_and_fails_a_missing_input()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        var input = await SeedInputAsync(connection, files.Path, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        using var host = ManifestTestHost.Build(connection, files.Path);
        await host.StartAsync(token);
        try
        {
            var finished = await WaitRowAsync(connection, Job(1).Id, ConversionJobStatus.Completed, token);
            Assert.NotNull(finished.OutputFilePath);
            var secondInput = await SeedInputAsync(connection, files.Path, Job(2, due: 36500));
            File.Delete(secondInput);
            await using (var db = Context(connection))
                await db.Database.ExecuteSqlInterpolatedAsync(
                    $"""UPDATE "ConversionJobs" SET "NextAttemptAt" = clock_timestamp() WHERE "Id" = {Job(2).Id}""", token);
            var failed = await WaitRowAsync(connection, Job(2).Id, ConversionJobStatus.Failed, token);
            Assert.Equal("missing_input", failed.FailureCode);
            Assert.Null(failed.OutputFilePath);
            await using var api = new TestApplication(connection, null);
            using var client = api.CreateClient();
            var published = await ApiRequests.Get(client, $"/api/conversion-jobs/{finished.Id}");
            var rejected = await ApiRequests.Get(client, $"/api/conversion-jobs/{failed.Id}");
            Assert.Equal((int)ConversionJobStatus.Completed, published.GetProperty("status").GetInt32());
            Assert.Equal(JsonValueKind.Null, published.GetProperty("outputFilePath").ValueKind);
            Assert.Equal(JsonValueKind.Null, rejected.GetProperty("errorMessage").ValueKind);
            Assert.Equal(Bytes, await File.ReadAllBytesAsync(input, token));
        }
        finally { await host.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Late_non_cooperative_processor_cannot_publish_and_discards_only_its_unsubmitted_output()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        var input = await SeedInputAsync(connection, files.Path, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var token = deadline.Token;
        var placed = new TaskCompletionSource<PrivateJobOutput>(TaskCreationOptions.RunContinuationsAsynchronously);
        var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var original = ManifestTestHost.Build(connection, files.Path,
            decorate: inner => new LateProcessor(inner, placed, lost, release));
        await original.StartAsync(token);
        try
        {
            var first = await placed.Task.WaitAsync(token);
            await ExpireAsync(connection, first.Owner.JobId, token);
            await lost.Task.WaitAsync(token);
            using var winner = ManifestTestHost.Build(connection, files.Path);
            await winner.StartAsync(token);
            try
            {
                var row = await WaitRowAsync(connection, first.Owner.JobId, ConversionJobStatus.Completed, token);
                Assert.Equal(2, row.AttemptCount);
                Assert.NotNull(row.OutputFilePath);
                Assert.NotEqual(first.Key, row.OutputFilePath);
                release.TrySetResult();
                var firstPath = Path.Combine(files.Path, first.Key);
                while (File.Exists(firstPath))
                    await Task.Delay(50, token);
                Assert.Equal(row.OutputFilePath, (await RowAsync(connection, row.Id, token)).OutputFilePath);
                Assert.True(File.Exists(Path.Combine(files.Path, row.OutputFilePath)));
                Assert.Equal(Bytes, await File.ReadAllBytesAsync(input, token));
            }
            finally { await winner.StopAsync(CancellationToken.None); }
        }
        finally
        {
            release.TrySetResult();
            await original.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Removed_root_schedules_bounded_retry_without_consuming_an_extra_attempt()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        await SeedInputAsync(connection, files.Path, Job(1));
        Directory.Delete(files.Path, recursive: true);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var token = deadline.Token;
        using var host = ManifestTestHost.Build(connection, files.Path);
        await host.StartAsync(token);
        try
        {
            var row = await WaitRowAsync(connection, Job(1).Id, ConversionJobStatus.Failed, token);
            Assert.Equal(3, row.AttemptCount);
            Assert.Equal("attempts_exhausted", row.FailureCode);
            Assert.Null(row.OutputFilePath);
            Assert.Null(row.NextAttemptAt);
            Assert.False(Directory.Exists(files.Path));
        }
        finally { await host.StopAsync(CancellationToken.None); }
    }

    private sealed class LateProcessor(IConversionJobProcessor inner, TaskCompletionSource<PrivateJobOutput> placed,
        TaskCompletionSource lost, TaskCompletionSource release) : IConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            var result = await inner.ProcessAsync(claim, cancellationToken);
            Assert.NotNull(result.Output);
            using var registration = cancellationToken.Register(() => lost.TrySetResult());
            placed.TrySetResult(result.Output);
            await release.Task;
            return result;
        }
    }

    [Fact]
    public async Task Killed_worker_leaves_private_orphan_and_only_the_recovered_owner_publishes()
    {
        var connection = await fixture.CreateDatabaseAsync();
        using var files = new TestRoot();
        var input = await SeedInputAsync(connection, files.Path, Job(1));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(50));
        var token = deadline.Token;
        var launch = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true };
        launch.ArgumentList.Add(typeof(WorkerChild).Assembly.Location);
        launch.ArgumentList.Add("--manifest-child");
        using var child = Process.Start(launch)!;
        try
        {
            await child.StandardInput.WriteLineAsync(connection.AsMemory(), token);
            await child.StandardInput.WriteLineAsync(files.Path.AsMemory(), token);
            child.StandardInput.Close();
            Assert.Equal("manifest-child: output placed", await child.StandardOutput.ReadLineAsync(token));
            child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync(token);
            Assert.NotEqual(0, child.ExitCode);
            var old = await RowAsync(connection, Job(1).Id, token);
            Assert.Equal(ConversionJobStatus.Processing, old.Status);
            Assert.Null(old.OutputFilePath);
            var orphan = new PrivateJobOutput(Owner(old));
            await AssertManifestAsync(files.Path, orphan, new(old.Id, old.UploadedFileId, old.SourceFormat,
                old.TargetFormat, old.AttemptCount, old.LeaseToken!.Value, old.LeaseExpiresAt!.Value, old.Kind), token);

            using var successor = ManifestTestHost.Build(connection, files.Path);
            await successor.StartAsync(token);
            try
            {
                var winner = await WaitRowAsync(connection, old.Id, ConversionJobStatus.Completed, token);
                Assert.Equal(2, winner.AttemptCount);
                Assert.NotNull(winner.OutputFilePath);
                Assert.NotEqual(orphan.Key, winner.OutputFilePath);
                await using var services = Services(connection);
                await using var scope = services.CreateAsyncScope();
                Assert.Equal(JobTransitionOutcome.LostOwnership, await scope.ServiceProvider
                    .GetRequiredService<IConversionJobLifecycle>().CompleteAsync(Owner(old), token, orphan));
                var winnerPath = Path.Combine(files.Path, winner.OutputFilePath);
                using var manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(winnerPath, token));
                Assert.Equal(2, manifest.RootElement.GetProperty("attemptNumber").GetInt32());
                output.WriteLine("Synthetic manifest: " + manifest.RootElement.GetRawText());
                Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Bytes)),
                    manifest.RootElement.GetProperty("inputSha256").GetString());

                // Manual reconciliation in isolated storage. This process has exited, its
                // token no longer owns the row, and the committed pointer references another attempt.
                Assert.Null(winner.LeaseToken);
                File.Delete(Path.Combine(files.Path, orphan.Key));
                Assert.True(File.Exists(winnerPath));
                Assert.Equal(Bytes, await File.ReadAllBytesAsync(input, token));
                output.WriteLine($"Child killed after placement with exit {child.ExitCode}; orphan remained private, attempt 2 published a distinct pointer, and manual orphan deletion preserved the winner and input.");
            }
            finally { await successor.StopAsync(CancellationToken.None); }
        }
        finally
        {
            if (!child.HasExited)
                child.Kill(entireProcessTree: true);
            await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    private static LocalManagedJobStorage Storage(GeoPortal.Infrastructure.Data.GeoPortalDbContext db,
        string root, long limit = 100 * 1024 * 1024) =>
        new(db, Options.Create(new StorageOptions { UploadRootPath = root }),
            new DevelopmentManifestOptions { MaximumInputBytes = limit }, NullLogger<LocalManagedJobStorage>.Instance);

    private static async Task<string> SeedInputAsync(string connection, string root, params GeoPortal.Domain.Entities.ConversionJob[] jobs)
    {
        var id = await SeedAsync(connection, jobs);
        await using var db = Context(connection);
        var upload = await db.UploadedFiles.SingleAsync(row => row.Id == id);
        upload.StoredFileName = $"{Guid.NewGuid():N}.geojson";
        upload.FilePath = $"v1/{upload.ProjectId:N}/{upload.StoredFileName}";
        upload.FileSizeBytes = Bytes.Length;
        await db.SaveChangesAsync();
        var path = Path.Combine(root, upload.FilePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, Bytes);
        return path;
    }

    private static async Task<ConversionJobClaim> ClaimAsync(string connection, CancellationToken token)
    {
        await using var services = Services(connection);
        await using var scope = services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>().TryClaimAsync(token))!;
    }

    private static async Task<GeoPortal.Domain.Entities.ConversionJob> WaitRowAsync(
        string connection, Guid id, ConversionJobStatus status, CancellationToken token)
    {
        while (true)
        {
            var row = await RowAsync(connection, id, token);
            if (row.Status == status)
                return row;
            await Task.Delay(80, token);
        }
    }

    private static async Task AssertManifestAsync(string root, PrivateJobOutput output, ConversionJobClaim claim,
        CancellationToken token)
    {
        var bytes = await File.ReadAllBytesAsync(Path.Combine(root, output.Key), token);
        using var manifest = JsonDocument.Parse(bytes);
        var json = manifest.RootElement;
        Assert.Equal(11, json.EnumerateObject().Count());
        Assert.True(json.GetProperty("developmentPlaceholder").GetBoolean());
        Assert.Equal(claim.JobId, json.GetProperty("jobId").GetGuid());
        Assert.Equal(claim.UploadedFileId, json.GetProperty("uploadedFileId").GetGuid());
        Assert.Equal(claim.AttemptCount, json.GetProperty("attemptNumber").GetInt32());
        Assert.Equal(Bytes.Length, json.GetProperty("inputByteCount").GetInt64());
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Bytes)), json.GetProperty("inputSha256").GetString());
        Assert.DoesNotContain(claim.LeaseToken.ToString(), json.GetRawText());
        Assert.DoesNotContain(root, json.GetRawText());
    }

    private sealed class CommitFault(bool committed, bool alterPointer, string connection) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            if (!committed)
                throw new NpgsqlException("Synthetic failure before completion COMMIT");
            return ValueTask.FromResult(result);
        }

        public override async Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            if (alterPointer)
            {
                // A separate real write models an observed committed row with a different pointer.
                await using var probe = await OpenAsync(connection, cancellationToken);
                await ScalarAsync(probe, """UPDATE "ConversionJobs" SET "OutputFilePath" = 'synthetic/different-pointer'""",
                    cancellationToken);
            }
            throw new NpgsqlException("Synthetic lost completion acknowledgement");
        }
    }

    private sealed class TestRoot : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("geoportal-integration-manifest-");
        public string Path => _directory.FullName;
        public void Dispose()
        {
            if (Directory.Exists(Path))
                Directory.Delete(Path, recursive: true);
        }
    }
}
