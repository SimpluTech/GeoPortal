using GeoPortal.Worker;
using GeoPortal.Infrastructure.Storage;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddGeoPortalStorage(builder.Configuration);
if (!builder.AddDevelopmentManifestWorker())
    builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
