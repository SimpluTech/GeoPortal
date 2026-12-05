using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public interface IConversionJobService
{
    Task<List<ConversionJobResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ConversionJobResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<List<ConversionJobResponseDto>?> GetByUploadedFileIdAsync(Guid uploadedFileId, CancellationToken cancellationToken = default);

    Task<(ConversionJobResponseDto? Job, bool UploadFound)> CreateAsync(
        CreateConversionJobDto dto, CancellationToken cancellationToken);
}
