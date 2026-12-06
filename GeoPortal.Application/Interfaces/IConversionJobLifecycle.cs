namespace GeoPortal.Application.Interfaces;

public readonly record struct JobOwnership(Guid JobId, Guid LeaseToken);

public enum JobTransitionOutcome
{
    Applied,
    LostOwnership,
    Expired,
    Unconfirmed
}

public readonly record struct JobRecoveryResult(JobTransitionOutcome Outcome, int Count);

public interface IConversionJobLifecycle
{
    Task<JobTransitionOutcome> RenewAsync(JobOwnership owner, CancellationToken cancellationToken);
    Task<JobTransitionOutcome> CompleteAsync(JobOwnership owner, CancellationToken cancellationToken, PrivateJobOutput output);
    Task<JobTransitionOutcome> CompleteSyntheticAsync(JobOwnership owner, CancellationToken cancellationToken);
    Task<JobTransitionOutcome> FailAsync(JobOwnership owner, string failureCode, CancellationToken cancellationToken);
    Task<JobTransitionOutcome> RetryAsync(JobOwnership owner, string failureCode, CancellationToken cancellationToken);
    Task<JobRecoveryResult> RecoverAsync(CancellationToken cancellationToken);
}
