using GeoPortal.Infrastructure.Data;
using GeoPortal.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GeoPortal.Api.Dtos.Projects;

namespace GeoPortal.Api.Controllers
{
    [Route("api/projects")]
    [ApiController]
    public class ProjectsController : ControllerBase
    {
        private readonly GeoPortalDbContext _context;

        public ProjectsController(GeoPortalDbContext context)
        {
            _context = context;
        }

        // GET: api/projects
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var projects = await _context.Projects
                .Include(p => p.Customer)
                .Select(p => new ProjectResponseDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    CustomerId = p.CustomerId,
                    CustomerName = p.Customer.Name,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync();

            return Ok(projects);
        }

        // GET: api/projects/{id}
        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var project = await _context.Projects
                .Include(p => p.Customer)
                .Where(p => p.Id == id)
                .Select(p => new ProjectResponseDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    CustomerId = p.CustomerId,
                    CustomerName = p.Customer.Name,
                    CreatedAt = p.CreatedAt
                })
                .FirstOrDefaultAsync();

            if (project is null)
                return NotFound();

            return Ok(project);
        }

        // GET: api/projects/customer/{customerId}
        [HttpGet("customer/{customerId:guid}")]
        public async Task<IActionResult> GetByCustomerId(Guid customerId)
        {
            var customerExists = await _context.Customers
                .AnyAsync(c => c.Id == customerId);

            if (!customerExists)
                return NotFound(new { Error = "Customer not found." });

            var projects = await _context.Projects
                .Where(p => p.CustomerId == customerId)
                .Include(p => p.Customer)
                .Select(p => new ProjectResponseDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    CustomerId = p.CustomerId,
                    CustomerName = p.Customer.Name,
                    CreatedAt = p.CreatedAt
                })
                .ToListAsync();

            return Ok(projects);
        }

        // POST: api/projects
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateProjectDto dto)
        {
            var customerExists = await _context.Customers
                .AnyAsync(c => c.Id == dto.CustomerId);

            if (!customerExists)
                return BadRequest(new { Error = "CustomerId does not reference an existing customer." });

            var project = new Project
            {
                Name = dto.Name,
                Description = dto.Description,
                CustomerId = dto.CustomerId
            };

            _context.Projects.Add(project);
            await _context.SaveChangesAsync();

            var response = new ProjectResponseDto
            {
                Id = project.Id,
                Name = project.Name,
                Description = project.Description,
                CustomerId = project.CustomerId,
                CreatedAt = project.CreatedAt
            };

            return CreatedAtAction(nameof(GetById), new { id = project.Id }, response);
        }
    }
}