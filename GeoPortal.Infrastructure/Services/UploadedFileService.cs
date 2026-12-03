using GeoPortal.Application.Dtos.UploadedFiles;
using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using GeoPortal.Application.Uploads;
using GeoPortal.Domain.Entities;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GeoPortal.Infrastructure.Services;

public sealed class UploadedFileService(
    GeoPortalDbContext context,
    IFileStorageService storage,
    UploadOptions uploadOptions,
    ILogger<UploadedFileService> logger) : IUploadedFileService
{
    public async Task<List<UploadedFileResponseDto>> GetAllAsync()
    {
        var files = await context.UploadedFiles.AsNoTracking().Include(file => file.Project).ToListAsync();
        return files.Select(file => ToResponse(file, file.Project!.Name)).ToList();
    }

    public async Task<UploadedFileResponseDto?> GetByIdAsync(Guid id)
    {
        var file = await context.UploadedFiles.AsNoTracking().Include(file => file.Project)
            .FirstOrDefaultAsync(file => file.Id == id);
        return file is null ? null : ToResponse(file, file.Project!.Name);
    }

    public async Task<List<UploadedFileResponseDto>?> GetByProjectIdAsync(Guid projectId)
    {
        var name = await context.Projects.Where(project => project.Id == projectId)
            .Select(project => project.Name).FirstOrDefaultAsync();
        if (name is null)
            return null;

        var files = await context.UploadedFiles.AsNoTracking().Where(file => file.ProjectId == projectId)
            .ToListAsync();
        return files.Select(file => ToResponse(file, name)).ToList();
    }

    public async Task<UploadedFileResponseDto?> UploadAsync(
        Guid projectId, Stream stream, string originalFileName, long expectedBytes,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || expectedBytes <= 0)
            throw new UploadValidationException("A project identifier and a non-empty file are required.");

        if (expectedBytes > uploadOptions.MaxFileBytes)
            throw new UploadValidationException("The file exceeds the upload size limit.", UploadRejection.TooLarge);

        if (string.IsNullOrWhiteSpace(originalFileName) || originalFileName.Length > 255 ||
            originalFileName is "." or ".." || originalFileName.IndexOfAny(['/', '\\', ':']) >= 0 ||
            originalFileName.Any(char.IsControl))
            throw new UploadValidationException("Supply a filename without directory components or control characters.");

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!uploadOptions.AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new UploadValidationException("The file extension is not supported.", UploadRejection.UnsupportedExtension);

        var projectName = await context.Projects.Where(project => project.Id == projectId)
            .Select(project => project.Name).FirstOrDefaultAsync(cancellationToken);
        if (projectName is null)
            return null;

        var stored = await storage.SaveAsync(
            stream, extension, projectId, expectedBytes, uploadOptions.MaxFileBytes, cancellationToken);
        var file = new UploadedFile
        {
            ProjectId = projectId,
            OriginalFileName = originalFileName,
            StoredFileName = stored.FileName,
            FilePath = stored.Key,
            FileExtension = extension,
            FileSizeBytes = stored.SizeBytes
        };

        var commitAttempted = false;
        var committed = false;
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            context.UploadedFiles.Add(file);
            await context.SaveChangesAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            commitAttempted = true;
            await transaction.CommitAsync(CancellationToken.None);
            committed = true;
        }
        catch
        {
            if (!commitAttempted)
            {
                try
                {
                    storage.Delete(projectId, stored.Key);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning("Upload compensation failed for file {FileId}, project {ProjectId} ({ErrorType})",
                        file.Id, projectId, exception.GetType().Name);
                }
            }
            else if (!committed)
            {
                logger.LogWarning("Unconfirmed upload commit for file {FileId}, project {ProjectId}. File retained for reconciliation.",
                    file.Id, projectId);
            }

            throw;
        }

        return ToResponse(file, projectName);
    }

    private static UploadedFileResponseDto ToResponse(UploadedFile file, string projectName)
    {
        var managed = LocalFileStorageService.IsManagedKey(file.ProjectId, file.FilePath);
        return new UploadedFileResponseDto
        {
            Id = file.Id,
            OriginalFileName = Path.GetFileName(file.OriginalFileName.Replace('\\', '/')),
            StoredFileName = managed ? Path.GetFileName(file.FilePath) : null,
            FilePath = managed ? file.FilePath : null,
            FileExtension = file.FileExtension,
            FileSizeBytes = file.FileSizeBytes,
            Status = file.Status,
            ProjectId = file.ProjectId,
            ProjectName = projectName,
            CreatedAt = file.CreatedAt
        };
    }
}
