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

        var (job, error) = await jobs.CreateAsync(dto, cancellationToken);
        return error switch
        {
            RegistrationError.UploadMissing => Problem(statusCode: 404, detail: "Uploaded file not found."),
            RegistrationError.FileUnavailable => Problem(statusCode: 409,
                detail: "Upload the physical file through the multipart endpoint before creating a job."),
            RegistrationError.UnsupportedFormat => Problem(statusCode: 400,
                detail: "Unsupported source and target format combination.",
                extensions: new Dictionary<string, object?> { ["code"] = "unsupported_format" }),
            RegistrationError.InputTooLarge => Problem(statusCode: 413,
                detail: "GeoJSON to DXF accepts at most 16 MiB.",
                extensions: new Dictionary<string, object?> { ["code"] = "input_limit" }),
            null when job is not null => CreatedAtAction(nameof(GetById), new { id = job.Id }, job),
            _ => throw new InvalidOperationException("Invalid job registration outcome.")
        };
    }

    [HttpPatch("{id:guid}/status")]
    public IActionResult UpdateStatus() =>
        Problem(statusCode: 410, detail: "Public job status mutation is retired. Jobs remain pending until background processing is available.");
}
