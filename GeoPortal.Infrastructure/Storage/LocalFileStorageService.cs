using System.Buffers;
using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using GeoPortal.Application.Uploads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GeoPortal.Infrastructure.Storage;

public sealed class LocalFileStorageService(
    IOptions<StorageOptions> options, ILogger<LocalFileStorageService> logger) : IFileStorageService
{
    private readonly string _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.UploadRootPath));

    public async Task<StoredUpload> SaveAsync(
        Stream stream, string extension, Guid projectId, long expectedBytes,
        long maxBytes, CancellationToken cancellationToken = default)
    {
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var key = $"v1/{projectId:N}/{fileName}";
        var finalPath = Resolve(projectId, key) ?? throw new IOException("Invalid generated storage key.");
        var directory = Path.GetDirectoryName(finalPath)!;
        CheckDirectory(directory, create: true);
        var temporaryPath = Path.Combine(directory, $".{Guid.NewGuid():N}.partial");
        var ownsTemporary = false;
        var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            long written = 0;
            await using (var destination = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 64 * 1024, useAsync: true))
            {
                ownsTemporary = true;
                int read;
                while ((read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
                {
                    written += read;
                    if (written > maxBytes)
                        throw new UploadValidationException("The file exceeds the upload size limit.", UploadRejection.TooLarge);

                    await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                if (written == 0 || written != expectedBytes)
                    throw new UploadValidationException("The file is empty or its streamed length does not match the upload.");

                await destination.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, finalPath, overwrite: false);
            ownsTemporary = false;
            return new StoredUpload(key, fileName, written);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
            if (ownsTemporary)
            {
                try
                {
                    File.Delete(temporaryPath);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning("Partial upload cleanup failed for project {ProjectId} ({ErrorType})",
                        projectId, exception.GetType().Name);
                }
            }
        }
    }

    public bool Exists(Guid projectId, string key, string storedFileName, long sizeBytes)
    {
        var path = Resolve(projectId, key);
        if (path is null || sizeBytes <= 0 || Path.GetFileName(path) != storedFileName)
            return false;

        try
        {
            CheckDirectory(Path.GetDirectoryName(path)!, create: false);
            var attributes = File.GetAttributes(path);
            return (attributes & (FileAttributes.ReparsePoint | FileAttributes.Directory)) == 0 &&
                new FileInfo(path).Length == sizeBytes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Delete(Guid projectId, string key)
    {
        var path = Resolve(projectId, key) ?? throw new IOException("Invalid storage key.");
        CheckDirectory(Path.GetDirectoryName(path)!, create: false);
        File.Delete(path);
    }

    internal static bool IsManagedKey(Guid projectId, string key)
    {
        var parts = key.Split('/');
        return parts.Length == 3 && parts[0] == "v1" && parts[1] == projectId.ToString("N") &&
            parts[2].Length is >= 34 and <= 43 && parts[2][32] == '.' &&
            Guid.TryParseExact(parts[2][..32], "N", out _) &&
            parts[2][33..].All(char.IsAsciiLetterOrDigit);
    }

    private string? Resolve(Guid projectId, string key) => IsManagedKey(projectId, key)
        ? Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar))
        : null;

    internal static void CheckDirectory(string path, bool create)
    {
        var parent = Path.GetDirectoryName(path);
        if (parent is not null)
            CheckDirectory(parent, create);

        FileAttributes attributes;
        try
        {
            attributes = File.GetAttributes(path);
        }
        catch (Exception exception) when (create && exception is (FileNotFoundException or DirectoryNotFoundException))
        {
            Directory.CreateDirectory(path);
            attributes = File.GetAttributes(path);
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0 || (attributes & FileAttributes.Directory) == 0)
            throw new IOException("Storage directories must be real directories.");
    }
}
