using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using Microsoft.Extensions.Options;

namespace GeoPortal.Infrastructure.Storage;

public class LocalFileStorageService : IFileStorageService
{
    private readonly StorageOptions _storageOptions;

    public LocalFileStorageService(
        IOptions<StorageOptions> storageOptions)
    {
        _storageOptions = storageOptions.Value;
    }

    public async Task<string> SaveAsync(
        Stream stream,
        string originalFileName,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(originalFileName);

        var storedFileName =
            $"{Guid.NewGuid()}{extension}";

        var projectFolder =
            Path.Combine(
                _storageOptions.UploadRootPath,
                projectId.ToString());

        Directory.CreateDirectory(projectFolder);

        var fullPath =
            Path.Combine(projectFolder, storedFileName);

        await using var fileStream =
            new FileStream(fullPath, FileMode.Create);

        await stream.CopyToAsync(
            fileStream,
            cancellationToken);

        return fullPath.Replace("\\", "/");
    }
}