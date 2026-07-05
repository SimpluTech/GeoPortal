using GeoPortal.Application.Dtos.Projects;

namespace GeoPortal.Application.Interfaces;

public interface IProjectService
{
    Task<List<ProjectResponseDto>> GetAllAsync();
    Task<ProjectResponseDto?> GetByIdAsync(Guid id);
    Task<List<ProjectResponseDto>?> GetByCustomerIdAsync(Guid customerId);
    Task<ProjectResponseDto?> CreateAsync(CreateProjectDto dto);
}