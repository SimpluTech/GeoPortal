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
                return Problem(statusCode: 404, detail: "Project not found.");

            return Ok(files);
        }

        [HttpPost]
        public IActionResult Create() =>
            Problem(statusCode: 410, detail: "Metadata-only registration is retired. Use POST /api/uploaded-files/upload with multipart/form-data.");

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        public async Task<ActionResult<UploadedFileResponseDto>> Upload([FromForm] UploadFileRequest request, CancellationToken cancellationToken)
        {
            if (request.File == null || request.File.Length == 0)
            {
                return Problem(statusCode: 400, detail: "A non-empty file is required.");
            }

            await using var stream = request.File.OpenReadStream();
            var result = await _uploadedFileService.UploadAsync(
                request.ProjectId,
                stream,
                request.File.FileName,
                request.File.Length,
                cancellationToken);

            if (result == null)
            {
                return Problem(statusCode: 404, detail: "Project not found.");
            }

            return CreatedAtAction(
                nameof(GetById),
                new { id = result.Id },
                result);
        }
    }
}