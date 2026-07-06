using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public interface IConversionJobService
{
    Task<List<ConversionJobResponseDto>> GetAllAsync();

    Task<ConversionJobResponseDto?> GetByIdAsync(Guid id);

    Task<List<ConversionJobResponseDto>?> GetByUploadedFileIdAsync(Guid uploadedFileId);

    Task<ConversionJobResponseDto?> CreateAsync(CreateConversionJobDto dto);

    Task<ConversionJobResponseDto?> UpdateStatusAsync(Guid id, UpdateConversionJobStatusDto dto);
}