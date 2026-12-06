using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Jobs;
using GeoPortal.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace GeoPortal.IntegrationTests;

internal static class WorkerChild
{
    public static async Task<int> Main(string[] args)
    {
        if (args is not (["--queue-child"] or ["--manifest-child"]))
            return 2;

        var connection = await Console.In.ReadLineAsync() ?? "";
        using var host = args[0] == "--queue-child"
            ? QueueTestHost.Build(connection, new BlockingProcessor(), leaseSeconds: 12)
            : ManifestTestHost.Build(connection, await Console.In.ReadLineAsync() ?? "", blockAfterPlacement: true);
        await host.RunAsync();
        return 0;
    }

    private sealed class BlockingProcessor : ISyntheticConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            Console.WriteLine("queue-child: committed claim observed");
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new(ProcessingOutcome.Completed);
        }
    }
}

internal static class QueueTestHost
{
    public static IHost Build(string connection, IConversionJobProcessor processor, bool enabled = true,
        int leaseSeconds = 8, Action<ILoggingBuilder>? logging = null)
    {
        var parsed = new NpgsqlConnectionStringBuilder(connection);
        if (parsed.Port == 5435 || parsed.Database?.StartsWith("geoportal_test_", StringComparison.Ordinal) != true ||
            parsed.Host is not ("127.0.0.1" or "localhost" or "::1"))
            throw new InvalidOperationException("Queue tests require an isolated loopback test database.");

        var builder = Host.CreateApplicationBuilder();
        builder.Logging.ClearProviders();
        logging?.Invoke(builder.Logging);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JobClaims:Enabled"] = enabled.ToString(),
            ["JobClaims:LeaseSeconds"] = leaseSeconds.ToString(),
            ["JobClaims:RenewalMilliseconds"] = "500",
            ["JobClaims:OperationTimeoutMilliseconds"] = "750",
            ["JobClaims:PollMilliseconds"] = "100",
            ["JobClaims:MaximumBackoffMilliseconds"] = "800",
            ["JobClaims:ShutdownMilliseconds"] = "1500",
            ["JobClaims:FirstRetryMilliseconds"] = "250",
            ["JobClaims:LaterRetryMilliseconds"] = "500",
            ["JobClaims:RetryJitterMilliseconds"] = "0"
        });
        builder.Services.AddGeoPortalDatabase(connection).AddGeoPortalJobClaims(builder.Configuration);
        builder.Services.AddScoped<IConversionJobProcessor>(_ => processor);
        builder.Services.AddHostedService<QueueWorker>();
        return builder.Build();
    }
}
