using System.Text.Json;
using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

public sealed class GeoJsonStructureReader : IGeoJsonStructureReader
{
    public async Task<(JsonDocument Document, ValidationSummary Summary)> ReadAsync(Stream input, CancellationToken token)
    {
        try
        {
            var (document, summary) = await GeoJsonStructuralValidator.ReadStrictAsync(input, token);
            return (document, new(summary.GeometryType, summary.Features, summary.Positions));
        }
        catch (GeoJsonValidationException error)
        {
            throw new InvalidGeoJsonInputException(error.Code);
        }
    }
}
