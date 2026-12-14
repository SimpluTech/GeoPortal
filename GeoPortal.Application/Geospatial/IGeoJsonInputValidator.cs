namespace GeoPortal.Application.Geospatial;

/// <summary>Validates input and writes the validated interchange to a borrowed stream.</summary>
public interface IGeoJsonInputValidator
{
    Task ValidateAsync(Stream input, Stream interchange, CancellationToken cancellationToken);
}

public sealed class InvalidGeoJsonInputException(string code) : IOException(code)
{
    public string Code { get; } = code;
}
