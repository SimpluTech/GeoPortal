using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Domain.Enums;
using GeoPortal.Infrastructure.Storage;

namespace GeoPortal.Infrastructure.Jobs;

/// <summary>Sends each claim to the processor for its kind. Any other kind fails permanently.</summary>
public sealed class KindRoutedJobProcessor(
    DevelopmentManifestProcessor manifest, GeoJsonDxfJobProcessor dxf) : IConversionJobProcessor
{
    public Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken) =>
        claim.Kind switch
        {
            ConversionJobKind.SyntheticManifest => manifest.ProcessAsync(claim, cancellationToken),
            ConversionJobKind.GeoJsonDxfDegreesV1 => dxf.ProcessAsync(claim, cancellationToken),
            _ => Task.FromResult(new ProcessingResult(ProcessingOutcome.PermanentFailure, "unsupported_job_kind"))
        };
}
