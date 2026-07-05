using GeoPortal.Api.Dtos.UploadedFiles;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Api.Controllers;

[Route("api/uploaded-files")]
[ApiController]
public class UploadedFilesController : ControllerBase
{
    private readonly GeoPortalDbContext _context;

    public UploadedFilesController(GeoPortalDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var files = await _context.UploadedFiles
            .Include(f => f.Project)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                StoredFileName = f.StoredFileName,
                OriginalFileName = f.OriginalFileName,
                FilePath = f.FilePath,
                FileSizeBytes = f.FileSizeBytes,
                FileExtension = f.FileExtension,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project.Name,
                CreatedAt = f.CreatedAt
            })
            .ToListAsync();

        return Ok(files);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var file = await _context.UploadedFiles
            .Include(f => f.Project)
            .Where(f => f.Id == id)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                StoredFileName = f.StoredFileName,
                OriginalFileName = f.OriginalFileName,
                FilePath = f.FilePath,
                FileSizeBytes = f.FileSizeBytes,
                FileExtension = f.FileExtension,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project.Name,
                CreatedAt = f.CreatedAt
            })
            .FirstOrDefaultAsync();

        if (file is null)
            return NotFound();

        return Ok(file);
    }

    [HttpGet("project/{projectId:guid}")]
    public async Task<IActionResult> GetByProjectId(Guid projectId)
    {
        var projectExists = await _context.Projects
            .AnyAsync(p => p.Id == projectId);

        if (!projectExists)
            return NotFound(new { Error = "Project not found." });

        var files = await _context.UploadedFiles
            .Where(f => f.ProjectId == projectId)
            .Include(f => f.Project)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                StoredFileName = f.StoredFileName,
                OriginalFileName = f.OriginalFileName,
                FilePath = f.FilePath,
                FileSizeBytes = f.FileSizeBytes,
                FileExtension = f.FileExtension,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project.Name,
                CreatedAt = f.CreatedAt
            })
            .ToListAsync();

        return Ok(files);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUploadedFileDto dto)
    {
        var projectExists = await _context.Projects
            .AnyAsync(p => p.Id == dto.ProjectId);

        if (!projectExists)
            return BadRequest(new { Error = "ProjectId does not reference an existing project." });

        var uploadedFile = new UploadedFile
        {
            StoredFileName = dto.StoredFileName,
            OriginalFileName = dto.OriginalFileName,
            FilePath = dto.FilePath,
            FileExtension = dto.FileExtension,
            FileSizeBytes = dto.FileSizeBytes,
            ProjectId = dto.ProjectId,
            Status = UploadedFileStatus.Uploaded
        };

        _context.UploadedFiles.Add(uploadedFile);
        await _context.SaveChangesAsync();

        var response = new UploadedFileResponseDto
        {
            Id = uploadedFile.Id,
            StoredFileName = uploadedFile.StoredFileName,
            OriginalFileName = uploadedFile.OriginalFileName,
            FilePath = uploadedFile.FilePath,
            FileExtension = uploadedFile.FileExtension,
            FileSizeBytes = uploadedFile.FileSizeBytes,
            Status = uploadedFile.Status,
            ProjectId = uploadedFile.ProjectId,
            CreatedAt = uploadedFile.CreatedAt
        };

        return CreatedAtAction(nameof(GetById), new { id = uploadedFile.Id }, response);
    }
}