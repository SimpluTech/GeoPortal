namespace GeoPortal.Application.Geospatial;

public enum ConversionExecutionOutcome
{
    Failed,
    Succeeded,
    TimedOut
}

/// <summary>Executes a single attempt through borrowed streams. The task must represent all work,
/// including teardown. The executor must honour cancellation and write sequentially before returning.</summary>
public interface IGeoJsonConversionExecutor
{
    Task<ConversionExecutionOutcome> ExecuteAsync(
        Stream normalisedInput, Stream output, CancellationToken cancellationToken);
}
