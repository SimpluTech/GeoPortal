namespace GeoPortal.Application.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveAsync(
        Stream stream,
        string originalFileName,
        Guid projectId,
        CancellationToken cancellationToken = default);
}