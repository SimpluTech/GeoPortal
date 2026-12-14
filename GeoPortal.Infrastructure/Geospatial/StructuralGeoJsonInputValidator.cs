using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

public sealed class StructuralGeoJsonInputValidator : IGeoJsonInputValidator
{
    public async Task ValidateAsync(Stream input, Stream interchange, CancellationToken cancellationToken)
    {
        try
        {
            await GeoJsonStructuralValidator.ValidateAndNormaliseAsync(input, interchange, cancellationToken);
        }
        catch (GeoJsonValidationException error)
        {
            throw new InvalidGeoJsonInputException(error.Code);
        }
    }
}
