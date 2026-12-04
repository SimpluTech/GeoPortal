using GeoPortal.Worker;
using GeoPortal.Infrastructure.Storage;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddGeoPortalStorage(builder.Configuration);
builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
