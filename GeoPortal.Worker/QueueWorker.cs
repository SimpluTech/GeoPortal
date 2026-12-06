using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Jobs;
using Microsoft.Extensions.Options;

namespace GeoPortal.Worker;

public sealed class QueueWorker(
    IServiceScopeFactory scopes, IServiceProviderIsService registrations,
    IOptions<JobClaimOptions> options, ILogger<QueueWorker> logger) : BackgroundService
{
    private JobClaimOptions Settings => options.Value;
    private volatile bool _shutdownDeadlineElapsed;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!Settings.Enabled || !registrations.IsService(typeof(IConversionJobProcessor)))
        {
            logger.LogInformation("Queue orchestration disabled");
            return;
        }

        var backoff = Settings.PollMilliseconds;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                var delay = Settings.PollMilliseconds;
                try
                {
                    var recovered = await DatabaseAsync<IConversionJobLifecycle, JobRecoveryResult>(
                        (jobs, token) => jobs.RecoverAsync(token), stoppingToken);
                    if (recovered.Outcome == JobTransitionOutcome.Unconfirmed)
                        throw new QueueUnavailableException();

                    if (recovered.Count > 0)
                        logger.LogInformation("Recovered {Count} expired attempts", recovered.Count);

                    stoppingToken.ThrowIfCancellationRequested();
                    var claim = await DatabaseAsync<IConversionJobClaimer, ConversionJobClaim?>(
                        (jobs, token) => jobs.TryClaimAsync(token), stoppingToken);
                    backoff = Settings.PollMilliseconds;
                    if (claim is not null)
                        await ProcessAsync(claim, stoppingToken);
                }
                catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                    (error is QueueUnavailableException or OperationCanceledException or TimeoutException ||
                        DatabaseAvailability.IsUnavailable(error)))
                {
                    delay = backoff;
                    backoff = Math.Min(backoff * 2, Settings.MaximumBackoffMilliseconds);
                    logger.LogWarning("Queue temporarily unavailable ({ErrorType}); retry in {DelayMs} ms",
                        error.GetType().Name, delay);
                }

                await Task.Delay(delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stop polling. Any outstanding lease will expire if it cannot be safely released.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMilliseconds(Settings.ShutdownMilliseconds));
        await base.StopAsync(deadline.Token);
        _shutdownDeadlineElapsed = deadline.IsCancellationRequested;
    }

    private async Task ProcessAsync(ConversionJobClaim claim, CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();
        var owner = new JobOwnership(claim.JobId, claim.LeaseToken);
        logger.LogInformation("Starting job {JobId} attempt {Attempt}", claim.JobId, claim.AttemptCount);
        using var processing = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        await using var scope = scopes.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<IConversionJobProcessor>();
        var work = RunProcessorAsync(processor, claim, processing.Token);

        // Keep the processor scope and the single active slot until the task actually exits.
        // Cancellation alone does not establish that it stopped.
        var ownsLease = await MaintainLeaseAsync(owner, work, processing, stoppingToken);
        var outcome = await work;
        var output = outcome?.Output;
        var shuttingDown = stoppingToken.IsCancellationRequested;
        if (output is not null && (!ownsLease || _shutdownDeadlineElapsed || shuttingDown ||
            outcome!.Value.Outcome != ProcessingOutcome.Completed))
        {
            // This attempt has not submitted completion. Once submitted, retain bytes
            // for reconciliation regardless of the response or caller cancellation.
            if (output.Owner == owner)
                scope.ServiceProvider.GetService<IPrivateJobOutputStorage>()?.DiscardUnsubmitted(output);
            output = null;
        }
        if (!ownsLease || _shutdownDeadlineElapsed)
            return;

        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(Settings.OperationTimeoutMilliseconds));
        try
        {
            var transition = await DatabaseAsync<IConversionJobLifecycle, JobTransitionOutcome>(
                (jobs, token) => shuttingDown || outcome is null
                    ? jobs.RetryAsync(owner, shuttingDown ? "worker_stopping" : "processor_cancelled", token)
                    : outcome.Value.Outcome switch
                    {
                        ProcessingOutcome.Completed when output is not null && output.Owner == owner => jobs.CompleteAsync(owner, token, output),
                        ProcessingOutcome.Completed when output is null && processor is ISyntheticConversionJobProcessor =>
                            jobs.CompleteSyntheticAsync(owner, token),
                        ProcessingOutcome.Completed => jobs.FailAsync(owner, "invalid_manifest_output", token),
                        ProcessingOutcome.PermanentFailure => jobs.FailAsync(owner, outcome.Value.FailureCode ?? "permanent_failure", token),
                        _ => jobs.RetryAsync(owner, outcome.Value.FailureCode ?? "retryable_failure", token)
                    }, deadline.Token);
            logger.LogInformation("Job {JobId} attempt {Attempt} transition {Outcome}",
                claim.JobId, claim.AttemptCount, transition);
            if (transition == JobTransitionOutcome.Unconfirmed && !shuttingDown)
                throw new QueueUnavailableException();
        }
        catch (OperationCanceledException)
        {
            logger.LogWarning("Job {JobId} transition deadline elapsed", claim.JobId);
            if (!shuttingDown)
                throw new QueueUnavailableException();
        }
    }

    private async Task<bool> MaintainLeaseAsync(JobOwnership owner, Task work,
        CancellationTokenSource processing, CancellationToken stoppingToken)
    {
        while (!work.IsCompleted && !stoppingToken.IsCancellationRequested)
        {
            using var delay = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            var next = Task.Delay(Settings.RenewalMilliseconds, delay.Token);
            if (await Task.WhenAny(work, next) == work || stoppingToken.IsCancellationRequested)
            {
                await delay.CancelAsync();
                return true;
            }

            JobTransitionOutcome renewal;
            try
            {
                renewal = await DatabaseAsync<IConversionJobLifecycle, JobTransitionOutcome>(
                    (jobs, token) => jobs.RenewAsync(owner, token), stoppingToken);
            }
            catch (Exception error) when (error is OperationCanceledException or TimeoutException ||
                DatabaseAvailability.IsUnavailable(error))
            {
                renewal = JobTransitionOutcome.Unconfirmed;
            }

            if (renewal == JobTransitionOutcome.Applied)
                continue;

            logger.LogWarning("Job {JobId} lease renewal rejected ({Outcome})", owner.JobId, renewal);
            await processing.CancelAsync();
            return false;
        }
        return true;
    }

    private async Task<TResult> DatabaseAsync<TService, TResult>(
        Func<TService, CancellationToken, Task<TResult>> operation, CancellationToken caller) where TService : notnull
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(caller);
        deadline.CancelAfter(TimeSpan.FromMilliseconds(Settings.OperationTimeoutMilliseconds * 2));
        await using var scope = scopes.CreateAsyncScope();
        return await operation(scope.ServiceProvider.GetRequiredService<TService>(), deadline.Token);
    }

    private async Task<ProcessingResult?> RunProcessorAsync(IConversionJobProcessor processor,
        ConversionJobClaim claim, CancellationToken token)
    {
        try
        {
            return await processor.ProcessAsync(claim, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return null;
        }
        catch (Exception error)
        {
            logger.LogWarning("Job {JobId} processor failed ({ErrorType})", claim.JobId, error.GetType().Name);
            return new(ProcessingOutcome.RetryableFailure, "processor_fault");
        }
    }

    private sealed class QueueUnavailableException : Exception;
}
