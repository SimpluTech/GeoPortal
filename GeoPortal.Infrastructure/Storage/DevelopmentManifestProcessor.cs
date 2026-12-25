using GeoPortal.Domain.Enums;
using System.Security.Cryptography;
using System.Text.Json;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;

namespace GeoPortal.Infrastructure.Storage;

public sealed class DevelopmentManifestProcessor(
    IManagedJobInput inputs, IPrivateJobOutputStorage outputs, DevelopmentManifestOptions limits) : IConversionJobProcessor
{
    public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
    {
        try
        {
            if (claim.Kind != ConversionJobKind.SyntheticManifest)
                return new(ProcessingOutcome.PermanentFailure, "unsupported_job_kind");

            if (!SafeFormat(claim.SourceFormat) || !SafeFormat(claim.TargetFormat))
                return new(ProcessingOutcome.PermanentFailure, "invalid_format_metadata");

            await using var input = await inputs.OpenAsync(claim, cancellationToken);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[64 * 1024];
            long total = 0;
            int read;
            while ((read = await input.Stream.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                total += read;
                if (total > limits.MaximumInputBytes)
                    throw new JobStorageException("input_limit_exceeded", false);
                if (total > input.ExpectedBytes)
                    throw new JobStorageException("input_size_mismatch", false);
                hash.AppendData(buffer, 0, read);
            }
            if (total != input.ExpectedBytes)
                throw new JobStorageException("input_size_mismatch", false);

            var manifest = JsonSerializer.SerializeToUtf8Bytes(new {
                schemaVersion = 1, developmentPlaceholder = true, jobId = claim.JobId,
                uploadedFileId = claim.UploadedFileId, attemptNumber = claim.AttemptCount,
                sourceFormat = claim.SourceFormat, requestedTargetFormat = claim.TargetFormat,
                inputByteCount = total, inputSha256 = Convert.ToHexStringLower(hash.GetHashAndReset()),
                processedAtUtc = DateTimeOffset.UtcNow, statement = "No GIS conversion was performed."
            });
            var output = await outputs.PlaceAsync(new(claim.JobId, claim.LeaseToken), manifest, cancellationToken);
            return new(ProcessingOutcome.Completed, Output: output);
        }
        catch (JobStorageException error)
        {
            return new(error.Retryable ? ProcessingOutcome.RetryableFailure : ProcessingOutcome.PermanentFailure, error.Code);
        }
        catch (UnauthorizedAccessException)
        {
            return new(ProcessingOutcome.RetryableFailure, "storage_permission_denied");
        }
        catch (IOException)
        {
            return new(ProcessingOutcome.RetryableFailure, "storage_io_uncertain");
        }
    }

    private static bool SafeFormat(string value) =>
        value.Length is >= 1 and <= 16 && char.IsAsciiLetterOrDigit(value[0]) &&
        value.All(character => char.IsAsciiLetterOrDigit(character) || character is '_' or '-');
}
