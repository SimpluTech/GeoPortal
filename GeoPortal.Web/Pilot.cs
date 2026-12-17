using GeoPortal.Api;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.RateLimiting;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using System.Threading.RateLimiting;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace GeoPortal.Web;

public sealed class PilotHost;

internal static class Pilot
{
    private const string Session = CookieAuthenticationDefaults.AuthenticationScheme;
    private const string Login = OpenIdConnectDefaults.AuthenticationScheme;
    private const string Page = "/check-geojson";
    private const string Api = "/api/geojson/validate";

    internal static void AddPilot(this WebApplicationBuilder builder)
    {
        var config = builder.Configuration;
        string Required(string name) => config["Pilot:" + name] is { } value && !string.IsNullOrWhiteSpace(value)
            ? value : throw new InvalidOperationException($"Missing Pilot:{name}.");

        var origin = Required("Origin");
        var issuer = Required("Issuer");
        var client = Required("ClientId");
        var secret = Required("ClientSecret");
        var certificate = Required("CertificatePath");
        var password = Required("CertificatePassword");
        var invited = Required("Subjects").Split(',', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.Ordinal);
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) || uri.Scheme != "https" ||
            uri.GetLeftPart(UriPartial.Authority) != origin || uri.UserInfo != "" ||
            !Uri.TryCreate(issuer, UriKind.Absolute, out var authority) || authority.Scheme != "https" ||
            authority.UserInfo != "" || authority.Query != "" || authority.Fragment != "" ||
            invited.Any(id => id is "" or "*" || id.Length > 255) || invited.Count > 50 ||
            !Path.IsPathFullyQualified(certificate) || config.GetSection("Kestrel:Endpoints").Exists() ||
            config.GetValue<bool>("ForwardedHeaders_Enabled"))
            throw new InvalidOperationException("Invalid pilot identity, origin or listener configuration.");

        var keys = Required("KeyDirectory");
        var keyCertificate = Required("KeyCertificatePath");
        if (!Path.IsPathFullyQualified(keys) || !Directory.Exists(keys) ||
            !Path.IsPathFullyQualified(keyCertificate) || keyCertificate == certificate)
            throw new InvalidOperationException("Invalid pilot key storage.");
        var protector = X509CertificateLoader.LoadPkcs12FromFile(keyCertificate,
            Required("KeyCertificatePassword"), X509KeyStorageFlags.EphemeralKeySet);
        using var rsa = protector.GetRSAPrivateKey();
        if (rsa is null || rsa.KeySize < 2048 || protector.NotAfter.ToUniversalTime() <= DateTime.UtcNow ||
            protector.NotBefore.ToUniversalTime() > DateTime.UtcNow)
            throw new InvalidOperationException("Invalid pilot key protection certificate.");
        // Bind the same leaf we check, including when a key has been reissued or repackaged.
        var tls = X509CertificateLoader.LoadPkcs12FromFile(certificate, password, X509KeyStorageFlags.EphemeralKeySet);
        using var tlsRsa = tls.GetRSAPublicKey();
        if (tlsRsa is not null && tlsRsa.ExportRSAPublicKey().AsSpan().SequenceEqual(rsa.ExportRSAPublicKey()))
            throw new InvalidOperationException("TLS and Data Protection must use distinct keys.");

        builder.WebHost.UseStaticWebAssets();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 5230, endpoint => endpoint.UseHttps(tls));
            options.Limits.MaxRequestBodySize = GeoJsonValidationService.MaximumBytes;
            options.Limits.MaxConcurrentConnections = 64;
        });
        builder.Services.AddDataProtection()
            .SetApplicationName($"GeoPortal.Pilot|{origin}|{issuer}|{client}")
            .PersistKeysToFileSystem(new DirectoryInfo(keys))
            .ProtectKeysWithCertificate(protector);
        builder.Services.AddAuthentication(Session)
            .AddCookie(Session, options =>
            {
                options.Cookie.Name = "__Host-GeoPortal";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
                options.SlidingExpiration = false;
            })
            .AddOpenIdConnect(Login, options =>
            {
                options.Authority = issuer;
                options.ClientId = client;
                options.ClientSecret = secret;
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.UsePkce = true;
                options.MapInboundClaims = false;
                options.SaveTokens = false;
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Events.OnTokenValidated = context =>
                {
                    if (context.SecurityToken.Issuer != issuer)
                        context.Fail("Unexpected issuer.");
                    return Task.CompletedTask;
                };
                options.Events.OnTicketReceived = context =>
                {
                    if (!invited.Contains(context.Principal?.FindFirstValue("sub") ?? ""))
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = 403;
                    }
                    return Task.CompletedTask;
                };
                options.Events.OnRemoteFailure = context =>
                {
                    context.HandleResponse();
                    context.Response.StatusCode = 403;
                    return Task.CompletedTask;
                };
            });
        builder.Services.AddAuthorizationBuilder().AddPolicy("Invited", policy =>
            policy.RequireAuthenticatedUser().RequireClaim("sub", invited));
        builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = "X-CSRF";
            options.Cookie.Name = "__Host-GeoPortal-Csrf";
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.HttpOnly = true;
        });
        builder.Services.AddSingleton<IGeoJsonStructureReader, GeoJsonStructureReader>();
        builder.Services.AddSingleton<IGeoJsonTopologyValidator, NetTopologySuiteGeoJsonValidator>();
        builder.Services.AddSingleton<GeoJsonValidationService>();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.AddPolicy("User", context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.FindFirstValue("sub")!, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                }));
        });
        builder.Services.AddSingleton(new SemaphoreSlim(2, 2));
        builder.Services.AddRequestTimeouts();
    }

    internal static void UsePilot(this WebApplication app)
    {
        var host = new Uri(app.Configuration["Pilot:Origin"]!).Authority;
        app.UseExceptionHandler(error => error.Run(context =>
            Results.Problem(statusCode: 500, detail: "The request failed.").ExecuteAsync(context)));
        app.Use(async (context, next) =>
        {
            var request = context.Request;
            if (!request.IsHttps || !string.Equals(request.Host.Value, host, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = 400;
                return;
            }
            context.Response.Headers.CacheControl = "no-cache, no-store";
            context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            var path = request.Path.Value!;
            if (path == "/healthz")
            {
                context.Response.StatusCode = 204;
                return;
            }
            if (path is not (Page or Api or "/signin-oidc" or "/sign-out") &&
                context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.StaticAssets.StaticAssetDescriptor>() is null)
            {
                context.Response.StatusCode = 404;
                return;
            }
            await next();
        });
        app.UseHsts();
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.Value is Page or Api or "/sign-out")
            {
                if (context.User.Identity?.IsAuthenticated != true)
                {
                    if (context.Request.Path == Page)
                        await context.ChallengeAsync(Login, new AuthenticationProperties { RedirectUri = Page });
                    else
                        context.Response.StatusCode = 401;
                    return;
                }
                var authorization = context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationService>();
                if (!(await authorization.AuthorizeAsync(context.User, null, "Invited")).Succeeded)
                {
                    context.Response.StatusCode = 403;
                    return;
                }
            }
            await next();
        });
        app.UseAuthorization();
        app.UseRateLimiter();
        app.UseRequestTimeouts();
        app.MapPost("/sign-out", async (HttpContext context, IAntiforgery csrf) =>
        {
            if (!context.Request.HasFormContentType ||
                !context.Request.ContentType!.StartsWith("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) ||
                !await csrf.IsRequestValidAsync(context))
                return Results.StatusCode(403);
            await context.SignOutAsync(Session);
            return Results.Text("Signed out of GeoPortal. Close this browser on a shared device.");
        });
        app.MapPost(Api, ValidateAsync).RequireRateLimiting("User").WithRequestTimeout(TimeSpan.FromSeconds(20));
    }

    private static async Task<IResult> ValidateAsync(HttpContext context, IAntiforgery csrf,
        GeoJsonValidationService validation, SemaphoreSlim slots, CancellationToken token)
    {
        if (!context.Request.Headers.ContainsKey("X-CSRF") || !await csrf.IsRequestValidAsync(context))
            return Results.StatusCode(403);
        if (!await slots.WaitAsync(0, token))
            return Results.StatusCode(429);
        try
        {
            return await LocalGeoJsonValidation.ValidateAsync(context, validation, token);
        }
        catch (BadHttpRequestException error)
        {
            return Results.Problem(statusCode: error.StatusCode, detail: "Invalid request body.");
        }
        finally
        {
            slots.Release();
        }
    }
}
