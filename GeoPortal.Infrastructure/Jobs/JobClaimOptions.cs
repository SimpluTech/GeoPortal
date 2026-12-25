using System.Globalization;
using GeoPortal.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GeoPortal.Infrastructure.Jobs;

public sealed class JobClaimOptions
{
    public int LeaseSeconds { get; set; } = 60;
    public int MaximumAttempts { get; set; } = 3;
    public int PollMilliseconds { get; set; } = 2000;
    public int RenewalMilliseconds { get; set; } = 15000;
    public int FirstRetryMilliseconds { get; set; } = 5000;
    public int LaterRetryMilliseconds { get; set; } = 30000;
    public int RetryJitterMilliseconds { get; set; } = 1000;
    public int RecoveryBatchSize { get; set; } = 32;
    public int MaximumBackoffMilliseconds { get; set; } = 30000;
    public int OperationTimeoutMilliseconds { get; set; } = 5000;
    public int ShutdownMilliseconds { get; set; } = 10000;
    public bool Enabled { get; set; }

    /// <summary>Explicit opt-in to claim genuine GeoJSON to DXF (Kind 1) jobs. Fail-closed default: Kind 0 only.</summary>
    public bool ClaimGeoJsonDxf { get; set; }
}

public static class JobClaimRegistration
{
    public static IServiceCollection AddGeoPortalJobClaims(
        this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("JobClaims");
        services.AddOptions<JobClaimOptions>()
            .Configure(options =>
            {
                options.LeaseSeconds = Read(section, nameof(options.LeaseSeconds), options.LeaseSeconds);
                options.MaximumAttempts = Read(section, nameof(options.MaximumAttempts), options.MaximumAttempts);
                options.PollMilliseconds = Read(section, nameof(options.PollMilliseconds), options.PollMilliseconds);
                options.RenewalMilliseconds = Read(section, nameof(options.RenewalMilliseconds), options.RenewalMilliseconds);
                options.FirstRetryMilliseconds = Read(section, nameof(options.FirstRetryMilliseconds), options.FirstRetryMilliseconds);
                options.LaterRetryMilliseconds = Read(section, nameof(options.LaterRetryMilliseconds), options.LaterRetryMilliseconds);
                options.RetryJitterMilliseconds = Read(section, nameof(options.RetryJitterMilliseconds), options.RetryJitterMilliseconds);
                options.RecoveryBatchSize = Read(section, nameof(options.RecoveryBatchSize), options.RecoveryBatchSize);
                options.MaximumBackoffMilliseconds = Read(section, nameof(options.MaximumBackoffMilliseconds), options.MaximumBackoffMilliseconds);
                options.OperationTimeoutMilliseconds = Read(section, nameof(options.OperationTimeoutMilliseconds), options.OperationTimeoutMilliseconds);
                options.ShutdownMilliseconds = Read(section, nameof(options.ShutdownMilliseconds), options.ShutdownMilliseconds);
                if (section[nameof(options.Enabled)] is { } enabled)
                    options.Enabled = bool.Parse(enabled);
                if (section[nameof(options.ClaimGeoJsonDxf)] is { } claimKind1)
                    options.ClaimGeoJsonDxf = bool.Parse(claimKind1);
            })
            .Validate(options => options.LeaseSeconds is >= 2 and <= 3600 &&
                options.RenewalMilliseconds >= 100 &&
                options.OperationTimeoutMilliseconds is >= 250 and <= 10000 &&
                (long)options.RenewalMilliseconds + 2L * options.OperationTimeoutMilliseconds < options.LeaseSeconds * 1000L,
                "JobClaims lease must leave room for renewal and two operation deadlines.")
            .Validate(options => options.MaximumAttempts is >= 1 and <= 100 &&
                options.RecoveryBatchSize is >= 1 and <= 256 &&
                options.PollMilliseconds is >= 50 and <= 30000 &&
                options.MaximumBackoffMilliseconds >= options.PollMilliseconds &&
                options.MaximumBackoffMilliseconds <= 120000,
                "JobClaims attempt, polling, backoff or recovery batch limit is invalid.")
            .Validate(options => options.FirstRetryMilliseconds is >= 50 and <= 300000 &&
                options.LaterRetryMilliseconds >= options.FirstRetryMilliseconds &&
                options.LaterRetryMilliseconds <= 300000 &&
                options.RetryJitterMilliseconds is >= 0 and <= 10000 &&
                options.ShutdownMilliseconds is >= 100 and <= 60000,
                "JobClaims retry delays, jitter or shutdown limit are invalid.")
            .ValidateOnStart();
        services.AddScoped<IConversionJobLifecycle, PostgresJobLifecycle>();
        return services.AddScoped<IConversionJobClaimer, PostgresJobClaimer>();
    }

    private static int Read(IConfiguration section, string key, int fallback) =>
        section[key] is not { } value ? fallback :
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : -1;
}
