using System.Net;
using GeoPortal.Application.Geospatial;
using GeoPortal.Infrastructure.Geospatial;
using Microsoft.Net.Http.Headers;

namespace GeoPortal.Api;

internal static class LocalGeoJsonValidation
{
    internal static void AddLocalValidation(this IServiceCollection services)
    {
        services.AddSingleton<IGeoJsonStructureReader, GeoJsonStructureReader>();
        services.AddSingleton<IGeoJsonTopologyValidator, NetTopologySuiteGeoJsonValidator>();
        services.AddSingleton<GeoJsonValidationService>();
        services.AddCors();
    }

    internal static void MapLocalValidation(this WebApplication app)
    {
        app.MapPost("/api/geojson/validate", (HttpContext context, GeoJsonValidationService service, CancellationToken token) =>
                context.Connection.RemoteIpAddress is { } address && IPAddress.IsLoopback(address)
                    ? ValidateAsync(context, service, token)
                    : Task.FromResult(Results.NotFound()))
            .RequireHost("localhost:*", "127.0.0.1:*", "localhost", "127.0.0.1")
            .RequireCors(policy => policy.WithOrigins("http://localhost:5229", "https://localhost:7065")
                .WithMethods("POST").WithHeaders("Content-Type"))
            .Accepts<Stream>("application/geo+json")
            .Produces<GeoJsonValidationReport>()
            .Produces<GeoJsonValidationReport>(400)
            .ProducesProblem(413).ProducesProblem(415);
    }

    internal static async Task<IResult> ValidateAsync(HttpContext context, GeoJsonValidationService service,
        CancellationToken token)
    {
        var request = context.Request;
        context.Response.Headers.CacheControl = "no-store";
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var type) ||
            !type.MediaType.Equals("application/geo+json", StringComparison.OrdinalIgnoreCase) ||
            (type.Charset.HasValue && !type.Charset.Equals("utf-8", StringComparison.OrdinalIgnoreCase)))
            return Results.Problem(statusCode: 415, detail: "Send UTF-8 application/geo+json.");
        if (request.ContentLength > GeoJsonValidationService.MaximumBytes)
            return TooLarge();

        try
        {
            var report = await service.ValidateAsync(request.Body, token);
            return Results.Json(report, statusCode: report.Structure.Code == "invalid_json" ? 400 : 200);
        }
        catch (InvalidGeoJsonInputException error) when (error.Code == "input_limit")
        {
            return TooLarge();
        }
        catch (InvalidGeoJsonInputException error) when (error.Code == "empty_input")
        {
            return Results.Problem(statusCode: 400, detail: "Send a non-empty GeoJSON document.");
        }
    }

    private static IResult TooLarge() => Results.Problem(statusCode: 413, detail: "The maximum size is 16 MiB.");
}
