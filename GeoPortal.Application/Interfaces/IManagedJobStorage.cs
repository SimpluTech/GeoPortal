using GeoPortal.Application.Dtos.ConversionJobs;

namespace GeoPortal.Application.Interfaces;

public sealed record ManagedJobInput(Stream Stream, long ExpectedBytes) : IAsyncDisposable
{
    public ValueTask DisposeAsync() => Stream.DisposeAsync();
}

public interface IManagedJobInput
{
    Task<ManagedJobInput> OpenAsync(ConversionJobClaim claim, CancellationToken cancellationToken);
}

public sealed record PrivateJobOutput
{
    public PrivateJobOutput(JobOwnership owner)
    {
        if (owner.JobId == Guid.Empty || owner.LeaseToken == Guid.Empty)
            throw new ArgumentException("An owned job attempt is required.", nameof(owner));
        Owner = owner;
    }

    public JobOwnership Owner { get; }

    public string Key => $"results/v1/{Owner.JobId:N}/{Owner.LeaseToken:N}/result.json";
}

public interface IPrivateJobOutputStorage
{
    Task<PrivateJobOutput> PlaceAsync(JobOwnership owner, ReadOnlyMemory<byte> manifest, CancellationToken cancellationToken);

    // Only for an output created by this attempt which has never been submitted for completion.
    void DiscardUnsubmitted(PrivateJobOutput output);
}

public sealed class JobStorageException(string code, bool retryable) : IOException(code)
{
    public string Code { get; } = code;
    public bool Retryable { get; } = retryable;
}
