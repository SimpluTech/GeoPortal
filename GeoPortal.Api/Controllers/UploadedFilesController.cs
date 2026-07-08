using GeoPortal.Application.Dtos.UploadedFiles;
using GeoPortal.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;
using GeoPortal.Api.Models;

namespace GeoPortal.Api.Controllers
{
    [Route("api/uploaded-files")]
    [ApiController]
    public class UploadedFilesController : ControllerBase
    {
        private readonly IUploadedFileService _uploadedFileService;

        public UploadedFilesController(IUploadedFileService uploadedFileService)
        {
            _uploadedFileService = uploadedFileService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var files = await _uploadedFileService.GetAllAsync();
            return Ok(files);
        }

        [HttpGet("{id:guid}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            var file = await _uploadedFileService.GetByIdAsync(id);

            if (file is null)
                return NotFound();

            return Ok(file);
        }

        [HttpGet("project/{projectId:guid}")]
        public async Task<IActionResult> GetByProjectId(Guid projectId)
        {
            var files = await _uploadedFileService.GetByProjectIdAsync(projectId);

            if (files is null)
                return NotFound(new { Error = "Project not found." });

            return Ok(files);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateUploadedFileDto dto)
        {
            var file = await _uploadedFileService.CreateAsync(dto);

            if (file is null)
                return BadRequest(new { Error = "ProjectId does not reference an existing project." });

            return CreatedAtAction(nameof(GetById), new { id = file.Id }, file);
        }

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UploadedFileResponseDto>> Upload([FromForm] UploadFileRequest request, CancellationToken cancellationToken)
        {
            if (request.File == null || request.File.Length == 0)
            {
                return BadRequest("No file was uploaded.");
            }

            var result = await _uploadedFileService.UploadAsync(
                request.ProjectId,
                request.File.OpenReadStream(),
                request.File.FileName,
                request.File.Length,
                cancellationToken);

            if (result == null)
            {
                return NotFound($"Project with ID '{request.ProjectId}' was not found.");
            }

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Id },
                result);
        }
    }
}