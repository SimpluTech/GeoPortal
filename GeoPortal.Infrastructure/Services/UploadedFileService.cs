using GeoPortal.Application.Dtos.UploadedFiles;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Services;

public class UploadedFileService : IUploadedFileService
{
    private readonly GeoPortalDbContext _context;

    public UploadedFileService(GeoPortalDbContext context)
    {
        _context = context;
    }

    public async Task<List<UploadedFileResponseDto>> GetAllAsync()
    {
        return await _context.UploadedFiles
            .Include(f => f.Project)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                OriginalFileName = f.OriginalFileName,
                StoredFileName = f.StoredFileName,
                FilePath = f.FilePath,
                FileExtension = f.FileExtension,
                FileSizeBytes = f.FileSizeBytes,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project!.Name,
                CreatedAt = f.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<UploadedFileResponseDto?> GetByIdAsync(Guid id)
    {
        return await _context.UploadedFiles
            .Include(f => f.Project)
            .Where(f => f.Id == id)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                OriginalFileName = f.OriginalFileName,
                StoredFileName = f.StoredFileName,
                FilePath = f.FilePath,
                FileExtension = f.FileExtension,
                FileSizeBytes = f.FileSizeBytes,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project!.Name,
                CreatedAt = f.CreatedAt
            })
            .FirstOrDefaultAsync();
    }

    public async Task<List<UploadedFileResponseDto>?> GetByProjectIdAsync(Guid projectId)
    {
        var projectExists = await _context.Projects
            .AnyAsync(p => p.Id == projectId);

        if (!projectExists)
            return null;

        return await _context.UploadedFiles
            .Include(f => f.Project)
            .Where(f => f.ProjectId == projectId)
            .Select(f => new UploadedFileResponseDto
            {
                Id = f.Id,
                OriginalFileName = f.OriginalFileName,
                StoredFileName = f.StoredFileName,
                FilePath = f.FilePath,
                FileExtension = f.FileExtension,
                FileSizeBytes = f.FileSizeBytes,
                Status = f.Status,
                ProjectId = f.ProjectId,
                ProjectName = f.Project!.Name,
                CreatedAt = f.CreatedAt
            })
            .ToListAsync();
    }

    public async Task<UploadedFileResponseDto?> CreateAsync(CreateUploadedFileDto dto)
    {
        var projectExists = await _context.Projects
            .AnyAsync(p => p.Id == dto.ProjectId);

        if (!projectExists)
            return null;

        var uploadedFile = new UploadedFile
        {
            OriginalFileName = dto.OriginalFileName,
            StoredFileName = dto.StoredFileName,
            FilePath = dto.FilePath,
            FileExtension = dto.FileExtension,
            FileSizeBytes = dto.FileSizeBytes,
            ProjectId = dto.ProjectId,
            Status = UploadedFileStatus.Uploaded
        };

        _context.UploadedFiles.Add(uploadedFile);
        await _context.SaveChangesAsync();

        return await GetByIdAsync(uploadedFile.Id);
    }
}