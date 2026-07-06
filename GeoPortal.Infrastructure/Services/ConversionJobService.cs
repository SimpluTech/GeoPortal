using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Services;

public class ConversionJobService : IConversionJobService
{
    private readonly GeoPortalDbContext _context;

    public ConversionJobService(GeoPortalDbContext context)
    {
        _context = context;
    }

    public async Task<List<ConversionJobResponseDto>> GetAllAsync()
    {
        return await _context.ConversionJobs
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
    }

    public async Task<ConversionJobResponseDto?> GetByIdAsync(Guid id)
    {
        return await _context.ConversionJobs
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
    }

    public async Task<List<ConversionJobResponseDto>?> GetByUploadedFileIdAsync(Guid uploadedFileId)
    {
        var uploadedFileExists = await _context.UploadedFiles
            .AnyAsync(f => f.Id == uploadedFileId);

        if (!uploadedFileExists)
            return null;

        return await _context.ConversionJobs
            .Include(j => j.UploadedFile)
            .Where(j => j.UploadedFileId == uploadedFileId)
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
    }

    public async Task<ConversionJobResponseDto?> CreateAsync(CreateConversionJobDto dto)
    {
        var uploadedFile = await _context.UploadedFiles
            .FirstOrDefaultAsync(f => f.Id == dto.UploadedFileId);

        if (uploadedFile is null)
            return null;

        var sourceFormat = uploadedFile.FileExtension.TrimStart('.').ToLower();

        var job = new ConversionJob
        {
            UploadedFileId = dto.UploadedFileId,
            SourceFormat = sourceFormat,
            TargetFormat = dto.TargetFormat.TrimStart('.').ToLower(),
            Status = ConversionJobStatus.Pending
        };

        _context.ConversionJobs.Add(job);
        await _context.SaveChangesAsync();

        return await GetByIdAsync(job.Id);
    }

    public async Task<ConversionJobResponseDto?> UpdateStatusAsync(Guid id, UpdateConversionJobStatusDto dto)
    {
        var job = await _context.ConversionJobs
            .Include(j => j.UploadedFile)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job is null)
            return null;

        job.Status = dto.Status;
        job.OutputFilePath = dto.OutputFilePath;
        job.ErrorMessage = dto.ErrorMessage;

        await _context.SaveChangesAsync();

        return new ConversionJobResponseDto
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
    }
}