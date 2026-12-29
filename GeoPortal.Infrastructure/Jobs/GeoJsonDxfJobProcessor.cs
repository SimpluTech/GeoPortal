using System.Text.RegularExpressions;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Geospatial;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain;
using GeoPortal.Domain.Enums;

namespace GeoPortal.Infrastructure.Jobs;

/// <summary>
/// M4.2: reopens the managed input of a genuine GeoJSON to DXF job and applies the accepted v0.5 validation.
/// It always ends the job with a permanent, deterministic failure. It never writes a DXF, a manifest or any output.
/// </summary>
public sealed partial class GeoJsonDxfJobProcessor(
    IManagedJobInput inputs, GeoJsonValidationService validation) : IConversionJobProcessor
{
    public const string NativeConversionUnavailable = "native_conversion_unavailable";

    public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
    {
        if (claim.Kind != ConversionJobKind.GeoJsonDxfDegreesV1)
            return Permanent("unsupported_job_kind");
        if (claim.SourceFormat != "geojson" || claim.TargetFormat != "dxf")
            return Permanent("invalid_format_metadata");

        try
        {
            await using var input = await inputs.OpenAsync(claim, cancellationToken);
            if (!ConversionPolicy.SupportsDxfSize(input.ExpectedBytes))
                return Permanent("input_limit");

            using var document = new MemoryStream(checked((int)input.ExpectedBytes));
            var buffer = new byte[64 * 1024];
            int read;
            while ((read = await input.Stream.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (document.Length + read > input.ExpectedBytes)
                    throw new JobStorageException("input_size_mismatch", false);
                document.Write(buffer, 0, read);
            }
            if (document.Length != input.ExpectedBytes)
                throw new JobStorageException("input_size_mismatch", false);

            document.Position = 0;
            GeoJsonValidationReport report;
            try
            {
                report = await validation.ValidateAsync(document, cancellationToken);
            }
            catch (Exception error) when (error is not (OperationCanceledException or IOException))
            {
                // An unexpected parser or geometry fault on this exact content repeats on every attempt.
                return Permanent("invalid_geojson");
            }
            if (report.Valid)
                return Permanent(NativeConversionUnavailable);
            return Permanent(Safe(report.Structure.Status == "failed" ? report.Structure.Code : report.Topology.Code));
        }
        catch (InvalidGeoJsonInputException error)
        {
            return Permanent(Safe(error.Code));
        }
        catch (InvalidGeoJsonTopologyException error)
        {
            return Permanent(Safe(error.Code));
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

    private static ProcessingResult Permanent(string code) => new(ProcessingOutcome.PermanentFailure, code);

    private static string Safe(string code) => FailureCode().IsMatch(code) ? code : "invalid_geojson";

    [GeneratedRegex("^[a-z][a-z0-9_]{0,63}$")]
    private static partial Regex FailureCode();
}
