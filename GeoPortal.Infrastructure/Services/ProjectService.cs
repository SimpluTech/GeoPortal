using GeoPortal.Application.Dtos.Projects;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Services;

public class ProjectService : IProjectService
{
    private readonly GeoPortalDbContext _context;

    public ProjectService(GeoPortalDbContext context)
    {
        _context = context;
    }

    public async Task<List<ProjectResponseDto>> GetAllAsync()
    {
        return await _context.Projects
            .Include(p => p.Customer)
            .Select(p => new ProjectResponseDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CustomerId = p.CustomerId,
                CustomerName = p.Customer!.Name,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<ProjectResponseDto?> GetByIdAsync(Guid id)
    {
        return await _context.Projects
            .Include(p => p.Customer)
            .Where(p => p.Id == id)
            .Select(p => new ProjectResponseDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CustomerId = p.CustomerId,
                CustomerName = p.Customer!.Name,
                CreatedAt = p.CreatedAt
            })
            .FirstOrDefaultAsync();
    }

    public async Task<List<ProjectResponseDto>?> GetByCustomerIdAsync(Guid customerId)
    {
        var customerExists = await _context.Customers
            .AnyAsync(c => c.Id == customerId);

        if (!customerExists)
            return null;

        return await _context.Projects
            .Where(p => p.CustomerId == customerId)
            .Include(p => p.Customer)
            .Select(p => new ProjectResponseDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CustomerId = p.CustomerId,
                CustomerName = p.Customer!.Name,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<ProjectResponseDto?> CreateAsync(CreateProjectDto dto)
    {
        var customerName = await _context.Customers.Where(c => c.Id == dto.CustomerId)
            .Select(c => c.Name).FirstOrDefaultAsync();

        if (customerName is null)
            return null;

        var project = new Project
        {
            Name = dto.Name.Trim(),
            Description = dto.Description,
            CustomerId = dto.CustomerId
        };

        _context.Projects.Add(project);
        await _context.SaveChangesAsync();

        return new ProjectResponseDto
        {
            Id = project.Id,
            Name = project.Name,
            Description = project.Description,
            CustomerId = project.CustomerId,
            CustomerName = customerName,
            CreatedAt = project.CreatedAt
        };
    }
}