using System.Linq.Expressions;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Entities;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Services;

public sealed class ConversionJobService(GeoPortalDbContext context, IFileStorageService storage) : IConversionJobService
{
    private static readonly Expression<Func<ConversionJob, ConversionJobResponseDto>> Summary = job =>
        new ConversionJobResponseDto
        {
            Id = job.Id,
            UploadedFileId = job.UploadedFileId,
            UploadedFileName = DisplayFileName(job.UploadedFile!.OriginalFileName),
            SourceFormat = job.SourceFormat,
            TargetFormat = job.TargetFormat,
            Status = job.Status,
            CreatedAt = job.CreatedAt
        };

    public Task<List<ConversionJobResponseDto>> GetAllAsync(CancellationToken cancellationToken = default) =>
        context.ConversionJobs.Select(Summary).ToListAsync(cancellationToken);

    public Task<ConversionJobResponseDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ConversionJobs.Where(job => job.Id == id).Select(Summary).FirstOrDefaultAsync(cancellationToken);

    public async Task<List<ConversionJobResponseDto>?> GetByUploadedFileIdAsync(Guid uploadedFileId, CancellationToken cancellationToken = default)
    {
        if (!await context.UploadedFiles.AnyAsync(file => file.Id == uploadedFileId, cancellationToken))
            return null;

        return await context.ConversionJobs.Where(job => job.UploadedFileId == uploadedFileId)
            .Select(Summary).ToListAsync(cancellationToken);
    }

    public async Task<(ConversionJobResponseDto? Job, bool UploadFound)> CreateAsync(
        CreateConversionJobDto dto, CancellationToken cancellationToken)
    {
        var file = await context.UploadedFiles.AsNoTracking()
            .FirstOrDefaultAsync(file => file.Id == dto.UploadedFileId, cancellationToken);
        if (file is null)
            return (null, false);

        cancellationToken.ThrowIfCancellationRequested();
        var fileAvailable = storage.Exists(file.ProjectId, file.FilePath, file.StoredFileName, file.FileSizeBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!fileAvailable)
            return (null, true);

        var job = new ConversionJob
        {
            UploadedFileId = file.Id,
            SourceFormat = file.FileExtension.TrimStart('.').ToLowerInvariant(),
            TargetFormat = dto.TargetFormat.TrimStart('.').ToLowerInvariant(),
            Status = ConversionJobStatus.Pending
        };

        context.ConversionJobs.Add(job);
        await context.SaveChangesAsync(cancellationToken);

        return (new ConversionJobResponseDto
        {
            Id = job.Id,
            UploadedFileId = job.UploadedFileId,
            UploadedFileName = DisplayFileName(file.OriginalFileName),
            SourceFormat = job.SourceFormat,
            TargetFormat = job.TargetFormat,
            Status = job.Status,
            CreatedAt = job.CreatedAt
        }, true);
    }

    private static string DisplayFileName(string name) => Path.GetFileName(name.Replace('\\', '/'));
}
