using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GeoPortal.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace GeoPortal.IntegrationTests;

internal static class ApiRequests
{
    public static readonly byte[] Content = """{"type":"FeatureCollection","features":[]}"""u8.ToArray();

    public static async Task<JsonElement> Read(HttpResponseMessage response, HttpStatusCode status)
    {
        using (response)
        {
            Assert.Equal(status, response.StatusCode);
            if ((int)status >= 400)
                Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var json = await response.Content.ReadFromJsonAsync<JsonElement>();
            if ((int)status >= 400)
                Assert.Equal((int)status, json.GetProperty("status").GetInt32());
            return json;
        }
    }

    public static Task<JsonElement> Get(HttpClient client, string url, HttpStatusCode status = HttpStatusCode.OK) =>
        Request(client.GetAsync(url), status);

    public static Task<JsonElement> Post(HttpClient client, string url, object body, HttpStatusCode status = HttpStatusCode.Created) =>
        Request(client.PostAsJsonAsync(url, body), status);

    public static async Task<Guid> Project(HttpClient client)
    {
        var customer = await Post(client, "/api/customers", new { name = "Synthetic", email = "test@example.invalid" });
        var project = await Post(client, "/api/projects", new { name = "Synthetic", customerId = Id(customer) });
        return Id(project);
    }

    public static Guid Id(JsonElement body) => body.GetProperty("id").GetGuid();

    public static async Task<JsonElement> Upload(
        HttpClient client, string projectId, string name = "test.geojson",
        byte[]? content = null, HttpStatusCode status = HttpStatusCode.Created, bool includeFile = true)
    {
        using var request = new MultipartFormDataContent();
        request.Add(new StringContent(projectId), "ProjectId");
        if (includeFile)
            request.Add(new ByteArrayContent(content ?? Content), "File", name);
        return await Request(client.PostAsync("/api/uploaded-files/upload", request), status);
    }

    public static async Task<T> WithDatabase<T>(TestApplication application, Func<GeoPortalDbContext, Task<T>> operation)
    {
        await using var scope = application.Services.CreateAsyncScope();
        return await operation(scope.ServiceProvider.GetRequiredService<GeoPortalDbContext>());
    }

    private static async Task<JsonElement> Request(Task<HttpResponseMessage> response, HttpStatusCode status) =>
        await Read(await response, status);
}
