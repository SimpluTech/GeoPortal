using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace GeoPortal.Api.Controllers;

[Route("api/conversion-jobs")]
[ApiController]
public class ConversionJobsController(IConversionJobService jobs) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken) => Ok(await jobs.GetAllAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var job = await jobs.GetByIdAsync(id, cancellationToken);
        return job is null ? NotFound() : Ok(job);
    }

    [HttpGet("uploaded-file/{uploadedFileId:guid}")]
    public async Task<IActionResult> GetByUploadedFileId(Guid uploadedFileId, CancellationToken cancellationToken)
    {
        var results = await jobs.GetByUploadedFileIdAsync(uploadedFileId, cancellationToken);
        return results is null ? Problem(statusCode: 404, detail: "Uploaded file not found.") : Ok(results);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateConversionJobDto dto, CancellationToken cancellationToken)
    {
        if (dto.UploadedFileId == Guid.Empty)
            return Problem(statusCode: 400, detail: "An uploaded file identifier is required.");

        var (job, uploadFound) = await jobs.CreateAsync(dto, cancellationToken);
        if (!uploadFound)
            return Problem(statusCode: 404, detail: "Uploaded file not found.");

        if (job is null)
            return Problem(statusCode: 409, detail: "Upload the physical file through the multipart endpoint before creating a job.");

        return CreatedAtAction(nameof(GetById), new { id = job.Id }, job);
    }

    [HttpPatch("{id:guid}/status")]
    public IActionResult UpdateStatus() =>
        Problem(statusCode: 410, detail: "Public job status mutation is retired. Jobs remain pending until background processing is available.");
}
