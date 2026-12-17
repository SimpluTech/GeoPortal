extern alias PilotWeb;

using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GeoPortal.Application.Geospatial;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace GeoPortal.IntegrationTests;

public sealed class PilotTests
{
    private const string Page = "/check-geojson";
    private const string Route = "/api/geojson/validate";
    private const string Point = """
        {"type":"Feature","properties":{"name":"private-data"},"geometry":{"type":"Point","coordinates":[12.34567,2]}}
        """;
    private const string Bow = """
        {"type":"Feature","properties":null,"geometry":{"type":"Polygon","coordinates":[[[0,0],[2,2],[0,2],[2,0],[0,0]]]}}
        """;

    private sealed class Pilot(string subjects = "invited", bool omitKeys = false,
        bool reuseKey = false, bool reissue = false) : WebApplicationFactory<PilotWeb::GeoPortal.Web.PilotHost>
    {
        private readonly DirectoryInfo keys = Directory.CreateTempSubdirectory();

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(keys.FullName))
                keys.Delete(true);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("Pilot:Origin", "https://localhost");
            builder.UseSetting("Pilot:Issuer", "https://issuer.invalid");
            builder.UseSetting("Pilot:ClientId", "test");
            builder.UseSetting("Pilot:ClientSecret", Guid.NewGuid().ToString("N"));
            var tlsPath = Path.Combine(keys.FullName, "tls.pfx");
            var password = Guid.NewGuid().ToString("N");
            builder.UseSetting("Pilot:CertificatePath", tlsPath);
            builder.UseSetting("Pilot:CertificatePassword", password);
            builder.UseSetting("Pilot:Subjects", subjects);
            if (omitKeys) return;
            var path = Path.Combine(keys.FullName, "test.pfx");
            using var rsa = RSA.Create(2048);
            var request = new CertificateRequest("CN=test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
            File.WriteAllBytes(path, certificate.Export(X509ContentType.Pfx, password));
            if (reuseKey && !reissue)
                File.Copy(path, tlsPath);
            else
            {
                using var independentKey = reuseKey ? null : ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var tlsRequest = independentKey is null
                    ? new CertificateRequest("CN=localhost", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                    : new CertificateRequest("CN=localhost", independentKey, HashAlgorithmName.SHA256);
                using var tls = tlsRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
                File.WriteAllBytes(tlsPath, tls.Export(X509ContentType.Pfx, password));
            }
            builder.UseSetting("Pilot:KeyDirectory", keys.FullName);
            builder.UseSetting("Pilot:KeyCertificatePath", path);
            builder.UseSetting("Pilot:KeyCertificatePassword", password);
            builder.ConfigureServices(services =>
                services.Configure<OpenIdConnectOptions>("OpenIdConnect", options =>
                    options.Configuration = new OpenIdConnectConfiguration
                    {
                        Issuer = "https://issuer.invalid",
                        AuthorizationEndpoint = "https://issuer.invalid/authorize"
                    }));
        }

        public HttpClient Client(string? subject = "invited", DateTimeOffset? expires = null)
        {
            var client = CreateClient(new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });
            if (subject != null)
            {
                // Protect a test-only ticket with this TestServer's own real cookie configuration.
                var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get("Cookies");
                var identity = new ClaimsIdentity([new Claim("sub", subject)], "Cookies");
                var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), "Cookies");
                ticket.Properties.ExpiresUtc = expires;
                client.DefaultRequestHeaders.Add("Cookie", options.Cookie.Name + "=" + options.TicketDataFormat.Protect(ticket));
            }
            return client;
        }
    }

    private static async Task AuthorisePost(HttpClient client)
    {
        var html = await client.GetStringAsync(Page);
        Assert.Contains("Restricted pilot", html);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        client.DefaultRequestHeaders.Add("X-CSRF", token);
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, string body = Point) =>
        client.PostAsync(Route, new StringContent(body, Encoding.UTF8, "application/geo+json"));

    [Theory]
    [InlineData("")]
    [InlineData("*")]
    public void MissingOrInvalidConfigurationFailsClosed(string subjects)
    {
        using var host = new Pilot(subjects);
        Assert.Throws<InvalidOperationException>(() => host.Client());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shared_key_in_separate_files_fails_startup_even_after_reissue(bool reissue)
    {
        using var host = new Pilot(reuseKey: true, reissue: reissue);
        var error = Assert.Throws<InvalidOperationException>(() => host.Client());
        Assert.Contains("distinct keys", error.Message);
    }

    [Fact]
    public void MissingKeyStorageFailsClosed()
    {
        using var host = new Pilot(omitKeys: true);
        Assert.Contains("Pilot:KeyDirectory", Assert.Throws<InvalidOperationException>(() => host.Client()).Message);
    }

    [Fact]
    public async Task ExpiredSessionCannotValidate()
    {
        await using var host = new Pilot();
        using var client = host.Client(expires: DateTimeOffset.UtcNow.AddMinutes(-1));
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get("Cookies");
        Assert.Equal(TimeSpan.FromMinutes(30), options.ExpireTimeSpan);
        Assert.False(options.SlidingExpiration);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client)).StatusCode);
    }

    [Fact]
    public async Task GatesPageAndApiAndDoesNotExposeBackend()
    {
        await using var host = new Pilot();
        using var anonymous = host.Client(null);
        using var challenge = await anonymous.GetAsync(Page);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Equal("issuer.invalid", challenge.Headers.Location?.Host);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(anonymous)).StatusCode);
        using var outside = host.Client("outside");
        Assert.Equal(HttpStatusCode.Forbidden, (await outside.GetAsync(Page)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(outside)).StatusCode);
        using var allowed = host.Client();
        Assert.Equal(HttpStatusCode.NotFound, (await allowed.GetAsync("/api/customers")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await allowed.GetAsync("/counter")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(allowed)).StatusCode);
        allowed.DefaultRequestHeaders.Host = "untrusted.invalid";
        allowed.DefaultRequestHeaders.Add("X-Forwarded-Host", "localhost");
        Assert.Equal(HttpStatusCode.BadRequest, (await allowed.GetAsync(Page)).StatusCode);
    }

    [Theory]
    [InlineData(Point, 200, "topology_ok")]
    [InlineData(Bow, 200, "invalid_topology")]
    [InlineData("{", 400, "structure_required")]
    public async Task InvitedSameOriginReport(string input, int status, string code)
    {
        await using var host = new Pilot();
        using var client = host.Client();
        await AuthorisePost(client);
        using var response = await Send(client, input);
        Assert.Equal(status, (int)response.StatusCode);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var report = JsonSerializer.Deserialize<GeoJsonValidationReport>(bytes, JsonSerializerOptions.Web)!;
        Assert.Equal(code, report.Topology.Code);
        Assert.Equal(input == Point, report.Valid);
        Assert.DoesNotContain("private-data", Encoding.UTF8.GetString(bytes));
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Null(host.Services.GetService<GeoPortal.Infrastructure.Data.GeoPortalDbContext>());
    }

    [Fact]
    public async Task RejectsOversizeAndBoundsConcurrencyAndRate()
    {
        await using var host = new Pilot();
        using var client = host.Client();
        await AuthorisePost(client);
        var slots = host.Services.GetRequiredService<SemaphoreSlim>();
        Assert.True(await slots.WaitAsync(0));
        Assert.True(await slots.WaitAsync(0));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Send(client)).StatusCode);
        slots.Release(2);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await Send(client, new string(' ', GeoJsonValidationService.MaximumBytes + 1))).StatusCode);
        for (var i = 0; i < 8; i++)
            Assert.Equal(HttpStatusCode.OK, (await Send(client)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Send(client)).StatusCode);
    }
}
