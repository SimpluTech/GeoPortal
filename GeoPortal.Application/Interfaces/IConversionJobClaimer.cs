using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public interface IConversionJobClaimer
{
    /// <summary>Claims one eligible job. A null result does not authorise any work.</summary>
    Task<ConversionJobClaim?> TryClaimAsync(CancellationToken cancellationToken);
}
