using GeoPortal.Application.Uploads;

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

    public void Validate()
    {
        if (MaxFileBytes <= 0 || MaxFileBytes > long.MaxValue - MultipartOverheadBytes ||
            AllowedExtensions.Length == 0 ||
            AllowedExtensions.Any(extension => extension is null || extension.Length is < 2 or > 11 ||
                extension[0] != '.' || !extension[1..].All(char.IsAsciiLetterOrDigit)))
        {
            throw new InvalidOperationException("Configure a positive upload size and at least one valid extension under Uploads.");
        }
    }

    public string ValidateFile(Guid projectId, string originalFileName, long expectedBytes)
    {
        if (projectId == Guid.Empty || expectedBytes <= 0)
            throw new UploadValidationException("A project identifier and a non-empty file are required.");

        if (expectedBytes > MaxFileBytes)
            throw new UploadValidationException("The file exceeds the upload size limit.", UploadRejection.TooLarge);

        if (string.IsNullOrWhiteSpace(originalFileName) || originalFileName.Length > 255 ||
            originalFileName is "." or ".." || originalFileName.IndexOfAny(['/', '\\', ':']) >= 0 ||
            originalFileName.Any(char.IsControl))
            throw new UploadValidationException("Supply a filename without directory components or control characters.");

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            throw new UploadValidationException("The file extension is not supported.", UploadRejection.UnsupportedExtension);

        return extension;
    }
}
