namespace GeoPortal.Application.Options;

public sealed class StorageOptions
{
    public string UploadRootPath { get; set; } = string.Empty;
}

public sealed class UploadOptions
{
    public const int MultipartOverheadBytes = 64 * 1024;

    public long MaxFileBytes { get; set; } = 100 * 1024 * 1024;
    public string[] AllowedExtensions { get; set; } = [".geojson", ".gpkg", ".dxf"];

    public long MaxRequestBytes => checked(MaxFileBytes + MultipartOverheadBytes);
}
