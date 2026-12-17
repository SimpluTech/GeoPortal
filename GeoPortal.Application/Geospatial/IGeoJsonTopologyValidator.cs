using System.Text.Json;

namespace GeoPortal.Application.Geospatial;

/// <summary>Checks XY topology in a structurally validated document while its JSON owner remains alive.</summary>
public interface IGeoJsonTopologyValidator
{
    void Validate(JsonElement document, CancellationToken cancellationToken);
}

public sealed class InvalidGeoJsonTopologyException(string code) : IOException(code)
{
    public string Code { get; } = code;
}
