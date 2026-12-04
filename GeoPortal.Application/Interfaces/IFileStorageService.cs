namespace GeoPortal.Application.Interfaces;

public interface IFileStorageService
{
    Task<StoredUpload> SaveAsync(
        Stream stream, string extension, Guid projectId, long expectedBytes,
        long maxBytes, CancellationToken cancellationToken = default);

    bool Exists(Guid projectId, string key, string storedFileName, long sizeBytes);
    void Delete(Guid projectId, string key);
}

public sealed record StoredUpload(string Key, string FileName, long SizeBytes);
