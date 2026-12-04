using GeoPortal.Application.Dtos.Customers;

namespace GeoPortal.Application.Interfaces;

public interface ICustomerService
{
    Task<List<CustomerResponseDto>> GetAllAsync(CancellationToken cancellationToken);
    Task<CustomerResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task<CustomerResponseDto> CreateAsync(string name, string email, CancellationToken cancellationToken);
}
