using System.Linq.Expressions;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain;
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
            Kind = job.Kind,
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

    public async Task<JobRegistration> CreateAsync(
        CreateConversionJobDto dto, CancellationToken cancellationToken)
    {
        var file = await context.UploadedFiles.AsNoTracking()
            .FirstOrDefaultAsync(file => file.Id == dto.UploadedFileId, cancellationToken);
        if (file is null)
            return new(null, RegistrationError.UploadMissing);

        var source = file.FileExtension.TrimStart('.').ToLowerInvariant();
        var target = dto.TargetFormat.TrimStart('.').ToLowerInvariant();
        var kind = ConversionPolicy.SelectKind(source, target);
        if (kind is null)
            return new(null, RegistrationError.UnsupportedFormat);
        if (file.FileSizeBytes <= 0)
            return new(null, RegistrationError.FileUnavailable);
        if (kind == ConversionJobKind.GeoJsonDxfDegreesV1 && !ConversionPolicy.SupportsDxfSize(file.FileSizeBytes))
            return new(null, RegistrationError.InputTooLarge);

        cancellationToken.ThrowIfCancellationRequested();
        var fileAvailable = storage.Exists(file.ProjectId, file.FilePath, file.StoredFileName, file.FileSizeBytes);
        cancellationToken.ThrowIfCancellationRequested();
        if (!fileAvailable)
            return new(null, RegistrationError.FileUnavailable);

        var job = new ConversionJob
        {
            UploadedFileId = file.Id,
            Kind = kind.Value,
            SourceFormat = source,
            TargetFormat = target,
            Status = ConversionJobStatus.Pending
        };

        context.ConversionJobs.Add(job);
        await context.SaveChangesAsync(cancellationToken);

        return new(new ConversionJobResponseDto
        {
            Id = job.Id,
            UploadedFileId = job.UploadedFileId,
            UploadedFileName = DisplayFileName(file.OriginalFileName),
            Kind = job.Kind,
            SourceFormat = job.SourceFormat,
            TargetFormat = job.TargetFormat,
            Status = job.Status,
            CreatedAt = job.CreatedAt
        });
    }

    private static string DisplayFileName(string name) => Path.GetFileName(name.Replace('\\', '/'));
}
