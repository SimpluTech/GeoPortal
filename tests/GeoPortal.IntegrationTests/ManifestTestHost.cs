using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Jobs;
using GeoPortal.Infrastructure.Storage;
using GeoPortal.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace GeoPortal.IntegrationTests;

internal static class ManifestTestHost
{
    internal static HostApplicationBuilder Configure(string connection, string root, bool claimGeoJsonDxf = false)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development
        });
        builder.Logging.ClearProviders();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection,
            ["Storage:UploadRootPath"] = root,
            ["DevelopmentManifest:Enabled"] = "true",
            ["DevelopmentManifest:AcknowledgeSyntheticData"] = "true",
            ["JobClaims:Enabled"] = "true",
            ["JobClaims:LeaseSeconds"] = "12",
            ["JobClaims:RenewalMilliseconds"] = "500",
            ["JobClaims:OperationTimeoutMilliseconds"] = "1500",
            ["JobClaims:PollMilliseconds"] = "100",
            ["JobClaims:MaximumBackoffMilliseconds"] = "800",
            ["JobClaims:ShutdownMilliseconds"] = "2000",
            ["JobClaims:FirstRetryMilliseconds"] = "150",
            ["JobClaims:LaterRetryMilliseconds"] = "300",
            ["JobClaims:RetryJitterMilliseconds"] = "0"
        });
        if (claimGeoJsonDxf)
            builder.Configuration["JobClaims:ClaimGeoJsonDxf"] = "true";
        return builder;
    }

    internal static IHost Build(string connection, string root, bool blockAfterPlacement = false,
        Func<IConversionJobProcessor, IConversionJobProcessor>? decorate = null, bool claimGeoJsonDxf = false)
    {
        var builder = Configure(connection, root, claimGeoJsonDxf);
        builder.Services.AddGeoPortalStorage(builder.Configuration);
        Assert.True(builder.AddDevelopmentManifestWorker());
        if (blockAfterPlacement)
            builder.Services.AddScoped<IConversionJobProcessor>(scope =>
                new BlockAfterPlacement(scope.GetRequiredService<DevelopmentManifestProcessor>()));
        if (decorate is not null)
            builder.Services.AddScoped<IConversionJobProcessor>(scope =>
                decorate(claimGeoJsonDxf ? scope.GetRequiredService<KindRoutedJobProcessor>() :
                    scope.GetRequiredService<DevelopmentManifestProcessor>()));
        return builder.Build();
    }

    private sealed class BlockAfterPlacement(DevelopmentManifestProcessor processor) : IConversionJobProcessor
    {
        public async Task<ProcessingResult> ProcessAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
        {
            var result = await processor.ProcessAsync(claim, cancellationToken);
            Assert.NotNull(result.Output);
            Console.WriteLine("manifest-child: output placed");
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return result;
        }
    }
}
