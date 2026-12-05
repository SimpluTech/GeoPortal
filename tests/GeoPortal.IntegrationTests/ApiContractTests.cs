using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using static GeoPortal.IntegrationTests.ApiRequests;

namespace GeoPortal.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ApiContractTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Customer_and_project_contracts_validate_input_and_ignore_overposting()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        using var swagger = await client.GetAsync("/swagger/v1/swagger.json");
        Assert.Equal(HttpStatusCode.OK, swagger.StatusCode);
        using var openApi = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApi.StatusCode);

        var injectedId = Guid.NewGuid();
        var created = await Post(client, "/api/customers", new
        {
            name = "Synthetic",
            email = "area@example.invalid",
            id = injectedId,
            createdAt = DateTime.UnixEpoch,
            projects = new[] { new { name = "Injected" } }
        });
        var customerId = Id(created);
        var customer = await Get(client, $"/api/customers/{customerId}");
        Assert.NotEqual(injectedId, customerId);
        Assert.Equal("Synthetic", customer.GetProperty("name").GetString());
        Assert.NotEqual(DateTime.UnixEpoch, customer.GetProperty("createdAt").GetDateTime());
        Assert.Empty(customer.GetProperty("projects").EnumerateArray());
        await Get(client, $"/api/customers/{injectedId}", HttpStatusCode.NotFound);
        await Post(client, "/api/customers", new { name = "", email = "invalid" }, HttpStatusCode.BadRequest);

        var project = await Post(client, "/api/projects", new { name = "Synthetic project", customerId });
        var readProject = await Get(client, $"/api/projects/{Id(project)}");
        Assert.Equal(customerId, readProject.GetProperty("customerId").GetGuid());
        await Post(client, "/api/projects", new { name = "Synthetic", customerId = injectedId }, HttpStatusCode.NotFound);
        await Post(client, "/api/projects", new { name = "Synthetic", customerId = "invalid" }, HttpStatusCode.BadRequest);
        await Post(client, "/api/projects", new { name = "", customerId }, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Customer_create_and_reads_preserve_the_wire_contract_with_related_rows_present()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var response = await client.PostAsJsonAsync("/api/customers", new
        {
            name = " Synthetic Survey ",
            email = "team@example.invalid",
            updatedAt = DateTime.UnixEpoch,
            licences = new[] { new { licenceKey = "SYNTHETIC-INJECTED" } }
        });
        var location = response.Headers.Location;
        var created = await Read(response, HttpStatusCode.Created);
        var id = Id(created);
        Assert.Equal(new Uri(client.BaseAddress!, $"/api/customers/{id}"), location);
        AssertCustomerShape(created, id);

        var updated = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        await WithDatabase(host, async db =>
        {
            var customer = await db.Customers.SingleAsync();
            Assert.Equal("Synthetic Survey", customer.Name);
            Assert.Null(customer.UpdatedAt);
            Assert.False(await db.Licences.AnyAsync());
            customer.UpdatedAt = updated;
            db.Projects.Add(new Project { CustomerId = customer.Id, Name = "Synthetic related project" });
            db.Licences.Add(new Licence { CustomerId = customer.Id, LicenceKey = "SYNTHETIC-RELATED", ExpiryDate = updated });
            return await db.SaveChangesAsync();
        });

        AssertCustomerShape(await Get(client, location!.AbsolutePath), id, updated);
        var list = await Get(client, "/api/customers");
        AssertCustomerShape(Assert.Single(list.EnumerateArray()), id, updated);
        await Get(client, $"/api/customers/{Guid.NewGuid()}", HttpStatusCode.NotFound);
        await Post(client, "/api/customers", new { name = new string('x', 201), email = "team@example.invalid" },
            HttpStatusCode.BadRequest);
        await Post(client, "/api/customers", new { name = "Synthetic", email = "invalid" },
            HttpStatusCode.BadRequest);
        Assert.Equal(1, await WithDatabase(host, db => db.Customers.CountAsync()));
    }

    private static void AssertCustomerShape(JsonElement body, Guid id, DateTime? updated = null)
    {
        Assert.Equal(["createdAt", "email", "id", "licences", "name", "projects", "updatedAt"],
            body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        Assert.Equal(id, Id(body));
        Assert.NotEqual(Guid.Empty, id);
        Assert.Equal("Synthetic Survey", body.GetProperty("name").GetString());
        Assert.Equal("team@example.invalid", body.GetProperty("email").GetString());
        Assert.Equal(DateTimeKind.Utc, body.GetProperty("createdAt").GetDateTime().Kind);
        if (updated is { } value)
            Assert.Equal(value, body.GetProperty("updatedAt").GetDateTime());
        else
            Assert.Equal(JsonValueKind.Null, body.GetProperty("updatedAt").ValueKind);
        Assert.Empty(body.GetProperty("projects").EnumerateArray());
        Assert.Empty(body.GetProperty("licences").EnumerateArray());
    }

    [Fact]
    public async Task Multipart_upload_persists_relative_key_exact_content_and_metadata()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var created = await Upload(client, projectId.ToString(), "synthetic.GEOJSON");
        var metadata = await Get(client, $"/api/uploaded-files/{Id(created)}");
        var row = await WithDatabase(host, db => db.UploadedFiles.SingleAsync(file => file.Id == Id(created)));
        Assert.Equal(projectId, row.ProjectId);
        Assert.Equal("synthetic.GEOJSON", row.OriginalFileName);
        Assert.Equal(Content.Length, row.FileSizeBytes);
        Assert.Equal(UploadedFileStatus.Uploaded, row.Status);
        Assert.Equal(row.FilePath, metadata.GetProperty("filePath").GetString());
        Assert.Equal(Content.Length, metadata.GetProperty("fileSizeBytes").GetInt64());
        Assert.False(Path.IsPathRooted(row.FilePath));
        Assert.StartsWith($"v1/{projectId:N}/", row.FilePath);
        Assert.False(metadata.GetRawText().Contains(host.StorageRoot, StringComparison.Ordinal));
        var fullPath = Path.GetFullPath(Path.Combine(host.StorageRoot, row.FilePath));
        Assert.StartsWith(host.StorageRoot + Path.DirectorySeparatorChar, fullPath);
        Assert.Equal(Content, await File.ReadAllBytesAsync(fullPath));
    }

    [Fact]
    public async Task Upload_validation_rejects_invalid_requests_without_creating_records_or_files()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = (await Project(client)).ToString();
        await Upload(client, "invalid", status: HttpStatusCode.BadRequest);
        await Upload(client, Guid.NewGuid().ToString(), status: HttpStatusCode.NotFound);
        await Upload(client, projectId, includeFile: false, status: HttpStatusCode.BadRequest);
        await Upload(client, projectId, content: [], status: HttpStatusCode.BadRequest);
        await Upload(client, projectId, "test.exe", status: HttpStatusCode.UnsupportedMediaType);
        await Upload(client, projectId, content: new byte[129], status: HttpStatusCode.RequestEntityTooLarge);
        await Upload(client, projectId, content: new byte[66 * 1024], status: HttpStatusCode.RequestEntityTooLarge);
        await Upload(client, projectId, "../file.geojson", status: HttpStatusCode.BadRequest);
        await Upload(client, projectId, "/tmp/file.geojson", status: HttpStatusCode.BadRequest);
        await Post(client, "/api/uploaded-files", new { projectId, filePath = "/tmp/legacy.geojson" }, HttpStatusCode.Gone);
        Assert.Equal(0, await WithDatabase(host, db => db.UploadedFiles.CountAsync()));
        Assert.Empty(Directory.EnumerateFiles(host.StorageRoot, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Job_creation_requires_managed_bytes_and_controls_job_state()
    {
        await using var host = await fixture.CreateApplicationAsync();
        using var client = host.CreateClient();
        var projectId = await Project(client);
        var legacyId = await WithDatabase(host, async db =>
        {
            var file = new UploadedFile
            {
                ProjectId = projectId, OriginalFileName = "legacy.geojson", StoredFileName = "legacy.geojson",
                FilePath = "/legacy/metadata.geojson", FileExtension = ".geojson", FileSizeBytes = 42
            };
            db.UploadedFiles.Add(file);
            await db.SaveChangesAsync();
            return file.Id;
        });

        var legacy = await Get(client, $"/api/uploaded-files/{legacyId}");
        Assert.Equal(JsonValueKind.Null, legacy.GetProperty("filePath").ValueKind);
        Assert.Equal(JsonValueKind.Null, legacy.GetProperty("storedFileName").ValueKind);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = legacyId, targetFormat = "gpkg" }, HttpStatusCode.Conflict);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = Guid.NewGuid(), targetFormat = "gpkg" }, HttpStatusCode.NotFound);

        var uploaded = await Upload(client, projectId.ToString());
        var fileId = Id(uploaded);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = fileId, targetFormat = "../invalid" }, HttpStatusCode.BadRequest);
        var job = await Post(client, "/api/conversion-jobs", new
        {
            uploadedFileId = fileId,
            targetFormat = "gpkg",
            status = (int)ConversionJobStatus.Completed,
            outputFilePath = "/tmp/injected",
            createdAt = DateTime.UnixEpoch
        });
        var jobId = Id(job);
        Assert.Equal((int)ConversionJobStatus.Pending, job.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Null, job.GetProperty("outputFilePath").ValueKind);
        Assert.NotEqual(DateTime.UnixEpoch, job.GetProperty("createdAt").GetDateTime());
        await Read(await client.PatchAsJsonAsync($"/api/conversion-jobs/{jobId}/status", new { status = 3 }), HttpStatusCode.Gone);
        var persisted = await Get(client, $"/api/conversion-jobs/{jobId}");
        Assert.Equal((int)ConversionJobStatus.Pending, persisted.GetProperty("status").GetInt32());
        Assert.Equal(fileId, persisted.GetProperty("uploadedFileId").GetGuid());

        var path = Path.Combine(host.StorageRoot, uploaded.GetProperty("filePath").GetString()!);
        var movedRoot = host.StorageRoot + "-unavailable";
        Directory.Move(host.StorageRoot, movedRoot);
        try
        {
            await Post(client, "/api/conversion-jobs", new { uploadedFileId = fileId, targetFormat = "gpkg" },
                HttpStatusCode.Conflict);
        }
        finally
        {
            Directory.Move(movedRoot, host.StorageRoot);
        }

        await File.WriteAllBytesAsync(path, [1]);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = fileId, targetFormat = "gpkg" }, HttpStatusCode.Conflict);
        File.Delete(path);
        await Post(client, "/api/conversion-jobs", new { uploadedFileId = fileId, targetFormat = "gpkg" }, HttpStatusCode.Conflict);
        Assert.Equal(1, await WithDatabase(host, db => db.ConversionJobs.CountAsync()));
    }
}
