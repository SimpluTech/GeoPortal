using System.Globalization;
using GeoPortal.Application.Geospatial;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Geospatial;
using GeoPortal.Infrastructure.Jobs;
using GeoPortal.Infrastructure.Storage;
using Npgsql;

namespace GeoPortal.Worker;

public static class DevelopmentManifestActivation
{
    public static bool AddDevelopmentManifestWorker(this HostApplicationBuilder builder)
    {
        var config = builder.Configuration;
        if (!ReadFlag(config["DevelopmentManifest:Enabled"]))
            return false;

        if (!builder.Environment.IsDevelopment() ||
            !ReadFlag(config["DevelopmentManifest:AcknowledgeSyntheticData"]) ||
            !ReadFlag(config["JobClaims:Enabled"]))
            throw new InvalidOperationException("Manifest processing requires Development and explicit synthetic-data and queue opt-in.");

        var connection = config.GetConnectionString("DefaultConnection");
        NpgsqlConnectionStringBuilder database;
        try { database = new NpgsqlConnectionStringBuilder(connection); }
        catch (ArgumentException) { throw new InvalidOperationException("Configure an isolated synthetic queue database."); }
        if (database.Host is not ("localhost" or "127.0.0.1" or "::1") || database.Port == 5435 ||
            database.Database is not { } name ||
            !(name.StartsWith("geoportal_test_", StringComparison.Ordinal) ||
              name.StartsWith("geoportal_synthetic_", StringComparison.Ordinal)))
            throw new InvalidOperationException("Manifest processing requires an isolated loopback synthetic queue database.");

        var inputLimit = new DevelopmentManifestOptions().MaximumInputBytes;
        if (config["DevelopmentManifest:MaximumInputBytes"] is { } raw &&
            (!long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out inputLimit) ||
                inputLimit is < 1 or > 1024L * 1024 * 1024))
            throw new InvalidOperationException("Manifest input limit must be between 1 byte and 1 GiB.");

        builder.Services.AddSingleton(new DevelopmentManifestOptions { MaximumInputBytes = inputLimit });
        builder.Services.AddGeoPortalDatabase(connection).AddGeoPortalJobClaims(config);
        builder.Services.AddScoped<LocalManagedJobStorage>();
        builder.Services.AddScoped<IManagedJobInput>(scope => scope.GetRequiredService<LocalManagedJobStorage>());
        builder.Services.AddScoped<IPrivateJobOutputStorage>(scope => scope.GetRequiredService<LocalManagedJobStorage>());
        builder.Services.AddScoped<DevelopmentManifestProcessor>();
        if (ReadFlag(config["JobClaims:ClaimGeoJsonDxf"]))
        {
            // M4.2 explicit opt-in: the claimer may also lease genuine jobs, and this host can process them safely.
            builder.Services.AddSingleton<IGeoJsonStructureReader, GeoJsonStructureReader>();
            builder.Services.AddSingleton<IGeoJsonTopologyValidator, NetTopologySuiteGeoJsonValidator>();
            builder.Services.AddSingleton<GeoJsonValidationService>();
            builder.Services.AddScoped<GeoJsonDxfJobProcessor>();
            builder.Services.AddScoped<KindRoutedJobProcessor>();
            builder.Services.AddScoped<IConversionJobProcessor>(scope => scope.GetRequiredService<KindRoutedJobProcessor>());
        }
        else
        {
            builder.Services.AddScoped<IConversionJobProcessor>(scope => scope.GetRequiredService<DevelopmentManifestProcessor>());
        }
        builder.Services.AddHostedService<QueueWorker>();
        return true;
    }

    private static bool ReadFlag(string? value) => value is not null && bool.Parse(value);
}
