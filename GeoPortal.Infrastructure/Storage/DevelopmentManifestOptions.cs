namespace GeoPortal.Infrastructure.Storage;

public sealed class DevelopmentManifestOptions
{
    public long MaximumInputBytes { get; init; } = 100 * 1024 * 1024;
    public const int MaximumOutputBytes = 4096;
}
