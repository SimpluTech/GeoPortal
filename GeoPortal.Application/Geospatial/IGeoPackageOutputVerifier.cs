namespace GeoPortal.Application.Geospatial;

/// <summary>An attempt-scoped capability issued by private staging.</summary>
public interface IStagedGeoPackage;

public interface IGeoPackageOutputVerifier
{
    GeoPackageVerificationResult Verify(IStagedGeoPackage package, CancellationToken cancellationToken);
}

public interface IPrivateGeoPackageStaging
{
    Task<GeoPackageVerificationResult> StageAndVerifyAsync(Stream source, CancellationToken cancellationToken = default);
}

public sealed record GeoPackageVerificationResult(string? FailureCode, int FeatureCount = 0)
{
    public bool Verified => FailureCode is null;
}
