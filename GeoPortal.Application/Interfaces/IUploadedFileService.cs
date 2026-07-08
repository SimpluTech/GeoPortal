using GeoPortal.Application.Dtos.UploadedFiles;

namespace GeoPortal.Application.Interfaces;

public interface IUploadedFileService
{
    Task<List<UploadedFileResponseDto>> GetAllAsync();

    Task<UploadedFileResponseDto?> GetByIdAsync(Guid id);

    Task<List<UploadedFileResponseDto>?> GetByProjectIdAsync(Guid projectId);

    Task<UploadedFileResponseDto?> CreateAsync(CreateUploadedFileDto dto);

    Task<UploadedFileResponseDto?> UploadAsync(
    Guid projectId,
    Stream stream,
    string originalFileName,
    long fileSizeBytes,
    CancellationToken cancellationToken = default);
}