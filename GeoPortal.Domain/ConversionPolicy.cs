using GeoPortal.Domain.Enums;

namespace GeoPortal.Domain;

public static class ConversionPolicy
{
    public const int MaximumGeoJsonBytes = 16 * 1024 * 1024;

    // The existing gpkg request is a development manifest, never a real conversion.
    public static ConversionJobKind? SelectKind(string source, string target) => (source, target) switch
    {
        ("geojson", "dxf") => ConversionJobKind.GeoJsonDxfDegreesV1,
        ("geojson", "gpkg") => ConversionJobKind.SyntheticManifest,
        _ => null
    };

    public static bool SupportsDxfSize(long bytes) => bytes is > 0 and <= MaximumGeoJsonBytes;
}
