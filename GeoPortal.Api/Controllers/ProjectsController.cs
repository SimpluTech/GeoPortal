using GeoPortal.Application.Dtos.Projects;
using GeoPortal.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GeoPortal.Api.Controllers
{
    [Route("api/projects")]
    [ApiController]
    public class ProjectsController : ControllerBase
    {
        private readonly IProjectService _projectService;

        public ProjectsController(IProjectService projectService)
        {
            _projectService = projectService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
        {
            var projects = await _projectService.GetAllAsync(cancellationToken);
            return Ok(projects);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
        {
            var project = await _projectService.GetByIdAsync(id, cancellationToken);

            if (project is null)
                return NotFound();

            return Ok(project);
        }

        [HttpGet("customer/{customerId:guid}")]
        public async Task<IActionResult> GetByCustomerId(Guid customerId, CancellationToken cancellationToken)
        {
            var projects = await _projectService.GetByCustomerIdAsync(customerId, cancellationToken);

            if (projects is null)
                return Problem(statusCode: 404, detail: "Customer not found.");

            return Ok(projects);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateProjectDto dto, CancellationToken cancellationToken)
        {
            if (dto.CustomerId == Guid.Empty)
                return Problem(statusCode: 400, detail: "A customer identifier is required.");

            var project = await _projectService.CreateAsync(dto, cancellationToken);

            if (project is null)
                return Problem(statusCode: 404, detail: "Customer not found.");

            return CreatedAtAction(nameof(GetById), new { id = project.Id }, project);
        }
    }
}