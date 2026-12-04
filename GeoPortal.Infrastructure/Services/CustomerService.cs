using System.Linq.Expressions;
using GeoPortal.Application.Dtos.Customers;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Services;

public sealed class CustomerService(GeoPortalDbContext context) : ICustomerService
{
    private static readonly Expression<Func<Customer, CustomerResponseDto>> Summary = customer =>
        new CustomerResponseDto(customer.Id, customer.Name, customer.Email, customer.CreatedAt, customer.UpdatedAt);

    public Task<List<CustomerResponseDto>> GetAllAsync(CancellationToken cancellationToken) =>
        context.Customers.Select(Summary).ToListAsync(cancellationToken);

    public Task<CustomerResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        context.Customers.Where(customer => customer.Id == id).Select(Summary).FirstOrDefaultAsync(cancellationToken);

    public async Task<CustomerResponseDto> CreateAsync(string name, string email, CancellationToken cancellationToken)
    {
        var customer = new Customer { Name = name.Trim(), Email = email.Trim() };
        context.Customers.Add(customer);
        await context.SaveChangesAsync(cancellationToken);
        return new CustomerResponseDto(customer.Id, customer.Name, customer.Email, customer.CreatedAt, customer.UpdatedAt);
    }
}
