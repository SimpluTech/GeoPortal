namespace GeoPortal.Application.Geospatial;

/// <summary>A single trusted synthetic generation. The caller retains the optional input stream.</summary>
public interface IClosedFixtureTransfer
{
    Task<FixtureTransferResult> TransferAsync(Stream? geoJson = null, CancellationToken cancellationToken = default);
}

public enum FixtureTransferOutcome
{
    Failed, StructuralMatch, FidelityMatch, AlreadyConsumed, InvalidInput, TopologyRejected,
    SourceRejected, IntegrityFailed, StagingFailed, CleanupFailed, VerificationFailed, Cancelled, TimedOut
}

public sealed record FixtureTransferResult(FixtureTransferOutcome Outcome, string? FailureCode = null,
    long Bytes = 0, string? Sha256 = null, int FeatureCount = 0);
