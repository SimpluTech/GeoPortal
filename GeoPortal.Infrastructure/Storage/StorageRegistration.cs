using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeoPortal.Infrastructure.Storage;

public static class StorageRegistration
{
    public static IServiceCollection AddGeoPortalStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<StorageOptions>()
            .Configure(options => options.UploadRootPath = configuration["Storage:UploadRootPath"] ?? string.Empty)
            .Validate(options => !string.IsNullOrWhiteSpace(options.UploadRootPath) &&
                Path.IsPathFullyQualified(options.UploadRootPath) &&
                Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.UploadRootPath)) !=
                    Path.GetPathRoot(options.UploadRootPath),
                "Storage:UploadRootPath must be an absolute path beneath the filesystem root.")
            .ValidateOnStart();

        return services.AddScoped<IFileStorageService, LocalFileStorageService>();
    }
}
