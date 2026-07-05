using GeoPortal.Api.Dtos.ConversionJobs;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GeoPortal.Api.Dtos.ConversionJobs;

namespace GeoPortal.Api.Controllers;

[Route("api/conversion-jobs")]
[ApiController]
public class ConversionJobsController : ControllerBase
{
    private readonly GeoPortalDbContext _context;

    public ConversionJobsController(GeoPortalDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var jobs = await _context.ConversionJobs
            .Include(j => j.UploadedFile)
            .Select(j => new ConversionJobResponseDto
            {
                Id = j.Id,
                UploadedFileId = j.UploadedFileId,
                UploadedFileName = j.UploadedFile!.OriginalFileName,
                SourceFormat = j.SourceFormat,
                TargetFormat = j.TargetFormat,
                Status = j.Status,
                OutputFilePath = j.OutputFilePath,
                ErrorMessage = j.ErrorMessage,
                CreatedAt = j.CreatedAt
            })
            .ToListAsync();

        return Ok(jobs);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var job = await _context.ConversionJobs
            .Include(j => j.UploadedFile)
            .Where(j => j.Id == id)
            .Select(j => new ConversionJobResponseDto
            {
                Id = j.Id,
                UploadedFileId = j.UploadedFileId,
                UploadedFileName = j.UploadedFile!.OriginalFileName,
                SourceFormat = j.SourceFormat,
                TargetFormat = j.TargetFormat,
                Status = j.Status,
                OutputFilePath = j.OutputFilePath,
                ErrorMessage = j.ErrorMessage,
                CreatedAt = j.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (job is null)
            return NotFound();

        return Ok(job);
    }

    [HttpGet("uploaded-file/{uploadedFileId:guid}")]
    public async Task<IActionResult> GetByUploadedFileId(Guid uploadedFileId)
    {
        var fileExists = await _context.UploadedFiles
            .AnyAsync(f => f.Id == uploadedFileId);

        if (!fileExists)
            return NotFound(new { Error = "Uploaded file not found." });

        var jobs = await _context.ConversionJobs
            .Where(j => j.UploadedFileId == uploadedFileId)
            .Include(j => j.UploadedFile)
            .Select(j => new ConversionJobResponseDto
            {
                Id = j.Id,
                UploadedFileId = j.UploadedFileId,
                UploadedFileName = j.UploadedFile!.OriginalFileName,
                SourceFormat = j.SourceFormat,
                TargetFormat = j.TargetFormat,
                Status = j.Status,
                OutputFilePath = j.OutputFilePath,
                ErrorMessage = j.ErrorMessage,
                CreatedAt = j.CreatedAt
            })
            .ToListAsync();

        return Ok(jobs);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateConversionJobDto dto)
    {
        var uploadedFile = await _context.UploadedFiles
            .FirstOrDefaultAsync(f => f.Id == dto.UploadedFileId);

        if (uploadedFile is null)
            return BadRequest(new { Error = "UploadedFileId does not reference an existing uploaded file." });

        var job = new ConversionJob
        {
            UploadedFileId = dto.UploadedFileId,
            SourceFormat = uploadedFile.FileExtension.Replace(".", "").ToLower(),
            TargetFormat = dto.TargetFormat.ToLower(),
            Status = ConversionJobStatus.Pending
        };

        _context.ConversionJobs.Add(job);
        await _context.SaveChangesAsync();

        var response = new ConversionJobResponseDto
        {
            Id = job.Id,
            UploadedFileId = job.UploadedFileId,
            UploadedFileName = uploadedFile.OriginalFileName,
            SourceFormat = job.SourceFormat,
            TargetFormat = job.TargetFormat,
            Status = job.Status,
            OutputFilePath = job.OutputFilePath,
            ErrorMessage = job.ErrorMessage,
            CreatedAt = job.CreatedAt
        };

        return CreatedAtAction(nameof(GetById), new { id = job.Id }, response);
    }

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateConversionJobStatusDto dto)
    {
        var job = await _context.ConversionJobs
            .Include(j => j.UploadedFile)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job is null)
            return NotFound();

        job.Status = dto.Status;
        job.OutputFilePath = dto.OutputFilePath;
        job.ErrorMessage = dto.ErrorMessage;
        job.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        var response = new ConversionJobResponseDto
        {
            Id = job.Id,
            UploadedFileId = job.UploadedFileId,
            UploadedFileName = job.UploadedFile?.OriginalFileName,
            SourceFormat = job.SourceFormat,
            TargetFormat = job.TargetFormat,
            Status = job.Status,
            OutputFilePath = job.OutputFilePath,
            ErrorMessage = job.ErrorMessage,
            CreatedAt = job.CreatedAt
        };

        return Ok(response);
    }
}