using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public interface IConversionJobService
{
    Task<List<ConversionJobResponseDto>> GetAllAsync();

    Task<ConversionJobResponseDto?> GetByIdAsync(Guid id);

    Task<List<ConversionJobResponseDto>?> GetByUploadedFileIdAsync(Guid uploadedFileId);

    Task<(ConversionJobResponseDto? Job, bool UploadFound)> CreateAsync(
        CreateConversionJobDto dto, CancellationToken cancellationToken);
}
