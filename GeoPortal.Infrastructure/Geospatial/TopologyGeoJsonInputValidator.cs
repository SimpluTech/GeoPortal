using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

/// <summary>Applies structural and topology checks to the same bounded document before passing through its bytes.</summary>
public sealed class TopologyGeoJsonInputValidator(IGeoJsonTopologyValidator topology) : IGeoJsonInputValidator
{
    public async Task ValidateAsync(Stream input, Stream interchange, CancellationToken cancellationToken)
    {
        try
        {
            await GeoJsonStructuralValidator.ValidateTopologyAsync(input, interchange, topology, cancellationToken);
        }
        catch (GeoJsonValidationException error)
        {
            throw new InvalidGeoJsonInputException(error.Code);
        }
    }
}
