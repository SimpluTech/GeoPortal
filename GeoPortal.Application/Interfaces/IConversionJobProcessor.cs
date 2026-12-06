using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public enum ProcessingOutcome { Completed, PermanentFailure, RetryableFailure }

public readonly record struct ProcessingResult(ProcessingOutcome Outcome, string? FailureCode = null, PrivateJobOutput? Output = null);

/// <summary>Runs one attempt. Durable effects require a separate ownership-guarded publication step.</summary>
public interface IConversionJobProcessor
{
    Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken);
}


/// <summary>Explicitly permits isolated, file-free synthetic completion.</summary>
public interface ISyntheticConversionJobProcessor : IConversionJobProcessor;
