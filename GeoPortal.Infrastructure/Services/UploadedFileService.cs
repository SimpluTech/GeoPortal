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
    private readonly IFileStorageService _fileStorageService;

    public UploadedFileService(
        GeoPortalDbContext context,
        IFileStorageService fileStorageService)
    {
        _context = context;
        _fileStorageService = fileStorageService;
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

    public async Task<UploadedFileResponseDto?> UploadAsync(
    Guid projectId,
    Stream stream,
    string originalFileName,
    long fileSizeBytes,
    CancellationToken cancellationToken = default)
    {
        var projectExists = await _context.Projects
            .AnyAsync(p => p.Id == projectId, cancellationToken);

        if (!projectExists)
            return null;

        var filePath = await _fileStorageService.SaveAsync(
            stream,
            originalFileName,
            projectId,
            cancellationToken);

        var uploadedFile = new UploadedFile
        {
            OriginalFileName = originalFileName,
            StoredFileName = Path.GetFileName(filePath),
            FilePath = filePath,
            FileExtension = Path.GetExtension(originalFileName),
            FileSizeBytes = fileSizeBytes,
            ProjectId = projectId,
            Status = UploadedFileStatus.Uploaded
        };

        _context.UploadedFiles.Add(uploadedFile);
        await _context.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(uploadedFile.Id);
    }
}