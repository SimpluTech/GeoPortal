using GeoPortal.Application.Dtos.UploadedFiles;

namespace GeoPortal.Application.Interfaces;

public interface IUploadedFileService
{
    Task<List<UploadedFileResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<UploadedFileResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<UploadedFileResponseDto>?> GetByProjectIdAsync(Guid projectId, CancellationToken cancellationToken = default);

    Task<UploadedFileResponseDto?> UploadAsync(
        Guid projectId, Stream stream, string originalFileName, long expectedBytes,
        CancellationToken cancellationToken = default);
}
