using GeoPortal.Application.Dtos.Projects;

namespace GeoPortal.Application.Interfaces;

public interface IProjectService
{
    Task<List<ProjectResponseDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<ProjectResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<List<ProjectResponseDto>?> GetByCustomerIdAsync(Guid customerId, CancellationToken cancellationToken = default);
    Task<ProjectResponseDto?> CreateAsync(CreateProjectDto dto, CancellationToken cancellationToken = default);
}