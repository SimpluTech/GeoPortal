using System.Net;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static GeoPortal.IntegrationTests.ApiRequests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DxfRegistrationTests(DatabaseFixture fixture)
{
    private const string Jobs = "/api/conversion-jobs";

    [Fact]
    public async Task Genuine_job_stays_pending_while_manifest_claims_the_next_job()
    {
        await using var api = await fixture.CreateApplicationAsync();
        using var client = api.CreateClient();
        var uploadedFileId = Id(await Upload(client, (await Project(client)).ToString(), "shape.GeoJSON"));
        var job = await Post(client, Jobs, new { uploadedFileId, targetFormat = ".DxF", kind = 0 });
        var id = Id(job);
        Assert.Equal("GeoJsonDxfDegreesV1", job.GetProperty("kind").GetString());
        Assert.Equal("dxf", job.GetProperty("targetFormat").GetString());
        Assert.Equal("GeoJsonDxfDegreesV1", (await Get(client, $"{Jobs}/{id}")).GetProperty("kind").GetString());

        var manifest = await Post(client, Jobs, new { uploadedFileId, targetFormat = "gpkg" });
        Assert.Equal("SyntheticManifest", manifest.GetProperty("kind").GetString());
        using var host = ManifestTestHost.Build(api.ConnectionString, api.StorageRoot);
        await using var scope = host.Services.CreateAsyncScope();
        var claimer = scope.ServiceProvider.GetRequiredService<IConversionJobClaimer>();
        var claim = await claimer.TryClaimAsync(CancellationToken.None);
        Assert.Equal(Id(manifest), claim!.JobId);
        Assert.Null(await claimer.TryClaimAsync(CancellationToken.None));

        await using var db = JobClaimTests.Context(api.ConnectionString);
        var row = await db.ConversionJobs.SingleAsync(j => j.Id == id);
        Assert.Equal(ConversionJobStatus.Pending, row.Status);
        Assert.Equal(0, row.AttemptCount);
        Assert.Null(row.OutputFilePath);
        Assert.Null(row.LeaseToken);
        foreach (var status in new[] { ConversionJobStatus.Processing, ConversionJobStatus.Completed })
        {
            var error = await Assert.ThrowsAsync<PostgresException>(() =>
                db.ConversionJobs.Where(j => j.Id == id).ExecuteUpdateAsync(set => set.SetProperty(j => j.Status, status)));
            Assert.Equal("CK_ConversionJobs_Kind", error.ConstraintName);
        }

        var downgrade = await Assert.ThrowsAsync<PostgresException>(() =>
            db.Database.MigrateAsync("20261205144357_ConversionJobQueueClaims"));
        Assert.Equal("P0001", downgrade.SqlState);
    }

    [Theory]
    [InlineData(16777216, HttpStatusCode.Created)]
    [InlineData(16777217, HttpStatusCode.RequestEntityTooLarge)]
    public async Task Registration_checks_real_multipart_files_at_the_conversion_limit(int size, HttpStatusCode expected)
    {
        // Allow both physical uploads. Only registration should enforce the 16 MiB conversion limit.
        await using var api = await fixture.CreateApplicationAsync(maxFileBytes: 17 * 1024 * 1024);
        using var client = api.CreateClient();
        var bytes = new byte[size];
        Array.Fill(bytes, (byte)' ');
        """{"type":"Feature","properties":null,"geometry":{"type":"Point","coordinates":[1,2]}}"""u8.CopyTo(bytes);
        var uploadedFileId = Id(await Upload(client, (await Project(client)).ToString(), content: bytes));
        await using var db = JobClaimTests.Context(api.ConnectionString);
        var upload = await db.UploadedFiles.SingleAsync(f => f.Id == uploadedFileId);
        Assert.Equal(size, upload.FileSizeBytes);
        Assert.Equal(size, new FileInfo(Path.Combine(api.StorageRoot, upload.FilePath)).Length);

        var response = await Post(client, Jobs, new { uploadedFileId, targetFormat = "dxf" }, expected);
        if (expected == HttpStatusCode.Created)
        {
            var job = await db.ConversionJobs.SingleAsync();
            Assert.Equal(Id(response), job.Id);
            Assert.Equal(ConversionJobKind.GeoJsonDxfDegreesV1, job.Kind);
        }
        else
        {
            Assert.Equal("input_limit", response.GetProperty("code").GetString());
            Assert.False(await db.ConversionJobs.AnyAsync());
        }
    }

    [Fact]
    public async Task Unsupported_pairs_and_oversized_metadata_return_safe_problems_without_jobs()
    {
        await using var api = await fixture.CreateApplicationAsync();
        using var client = api.CreateClient();
        var project = (await Project(client)).ToString();
        var geo = Id(await Upload(client, project));
        var other = Id(await Upload(client, project, "other.gpkg"));
        foreach (var (uploadedFileId, targetFormat) in new[] { (geo, "pdf"), (other, "dxf") })
        {
            var error = await Post(client, Jobs, new { uploadedFileId, targetFormat }, HttpStatusCode.BadRequest);
            Assert.Equal("unsupported_format", error.GetProperty("code").GetString());
        }

        await using var db = JobClaimTests.Context(api.ConnectionString);
        await db.UploadedFiles.Where(f => f.Id == geo).ExecuteUpdateAsync(set =>
            set.SetProperty(f => f.FileSizeBytes, 16777217L));
        var oversized = await Post(client, Jobs, new { uploadedFileId = geo, targetFormat = "dxf" },
            HttpStatusCode.RequestEntityTooLarge);
        Assert.Equal("input_limit", oversized.GetProperty("code").GetString());
        Assert.False(await db.ConversionJobs.AnyAsync());
    }
}
