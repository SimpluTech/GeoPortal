using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GeoPortal.Infrastructure.Storage;

public sealed class LocalManagedJobStorage(
    GeoPortalDbContext db,
    IOptions<StorageOptions> storage,
    DevelopmentManifestOptions limits,
    ILogger<LocalManagedJobStorage> logger) : IManagedJobInput, IPrivateJobOutputStorage
{
    private string Root => Path.GetFullPath(storage.Value.UploadRootPath);

    public async Task<ManagedJobInput> OpenAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
    {
        var file = await db.ConversionJobs.AsNoTracking()
            .Where(job => job.Id == claim.JobId && job.UploadedFileId == claim.UploadedFileId &&
                job.Status == ConversionJobStatus.Processing && job.LeaseToken == claim.LeaseToken &&
                job.LeaseExpiresAt > DateTime.UtcNow)
            .Select(job => new
            {
                job.UploadedFile!.ProjectId, job.UploadedFile.FilePath, job.UploadedFile.StoredFileName,
                job.UploadedFile.FileSizeBytes
            }).SingleOrDefaultAsync(cancellationToken);
        if (file is null)
            throw new JobStorageException("input_ownership_lost", true);

        if (!LocalFileStorageService.IsManagedKey(file.ProjectId, file.FilePath))
        {
            var legacy = !file.FilePath.StartsWith("v1/", StringComparison.Ordinal) &&
                !file.FilePath.Split('/', '\\').Contains("..");
            throw new JobStorageException(legacy ? "legacy_input_metadata" : "invalid_managed_key", false);
        }
        if (file.ProjectId == Guid.Empty || Path.GetFileName(file.FilePath) != file.StoredFileName)
            throw new JobStorageException("invalid_managed_key", false);
        if (file.FileSizeBytes > limits.MaximumInputBytes)
            throw new JobStorageException("input_limit_exceeded", false);
        if (file.FileSizeBytes <= 0)
            throw new JobStorageException("input_size_mismatch", false);

        var path = Path.Combine(Root, file.FilePath);
        var parent = Path.GetDirectoryName(path)!;
        CheckInputParent(parent);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var stream = LinuxRegularFile.Open(path);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (stream.Length != file.FileSizeBytes)
                    throw new JobStorageException("input_size_mismatch", false);
                return new ManagedJobInput(stream, file.FileSizeBytes);
            }
            catch
            {
                await stream.DisposeAsync();
                throw;
            }
        }
        catch (FileNotFoundException)
        {
            CheckInputParent(parent);
            throw new JobStorageException("missing_input", false);
        }
        catch (DirectoryNotFoundException)
        {
            throw new JobStorageException("storage_unavailable", true);
        }
        catch (UnauthorizedAccessException)
        {
            throw new JobStorageException("storage_permission_denied", true);
        }
        catch (IOException error) when (error is not JobStorageException)
        {
            throw new JobStorageException("storage_io_uncertain", true);
        }
    }

    private static void CheckInputParent(string parent)
    {
        try { LocalFileStorageService.CheckDirectory(parent, create: false); }
        catch (UnauthorizedAccessException) { throw new JobStorageException("storage_permission_denied", true); }
        catch (IOException) { throw new JobStorageException("storage_unavailable", true); }
    }

    public async Task<PrivateJobOutput> PlaceAsync(JobOwnership owner, ReadOnlyMemory<byte> manifest,
        CancellationToken cancellationToken)
    {
        if (manifest.Length is < 1 or > DevelopmentManifestOptions.MaximumOutputBytes)
            throw new JobStorageException("output_limit_exceeded", false);

        var output = new PrivateJobOutput(owner);
        var final = Path.Combine(Root, output.Key);
        var parent = Path.GetDirectoryName(final)!;
        var partial = Path.Combine(parent, $".{Guid.NewGuid():N}.partial");
        var ownsPartial = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            LocalFileStorageService.CheckDirectory(Root, create: false);
            CreatePrivateParents(parent);
            var options = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
                Options = FileOptions.Asynchronous
            };
            if (!OperatingSystem.IsWindows())
                options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            await using (var stream = new FileStream(partial, options))
            {
                ownsPartial = true;
                await stream.WriteAsync(manifest, cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(partial, final, overwrite: false);
            ownsPartial = false;
            return output;
        }
        catch (UnauthorizedAccessException) { throw new JobStorageException("storage_permission_denied", true); }
        catch (IOException) { throw new JobStorageException("output_placement_failed", true); }
        finally
        {
            if (ownsPartial)
                TryDelete(partial, owner.JobId);
        }
    }

    private void CreatePrivateParents(string parent)
    {
        var path = Root;
        foreach (var part in Path.GetRelativePath(path, parent).Split(Path.DirectorySeparatorChar))
        {
            path = Path.Combine(path, part);
            if (!Directory.Exists(path))
            {
                if (OperatingSystem.IsWindows())
                    Directory.CreateDirectory(path);
                else
                    Directory.CreateDirectory(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
            LocalFileStorageService.CheckDirectory(path, create: false);
            if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) &
                (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                 UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0)
                throw new UnauthorizedAccessException();
        }
    }

    public void DiscardUnsubmitted(PrivateJobOutput output) => TryDelete(Path.Combine(Root, output.Key), output.Owner.JobId);

    private void TryDelete(string path, Guid jobId)
    {
        try
        {
            LocalFileStorageService.CheckDirectory(Path.GetDirectoryName(path)!, create: false);
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Attempt-local cleanup failed for job {JobId} ({ErrorType})", jobId, error.GetType().Name);
        }
    }
}
