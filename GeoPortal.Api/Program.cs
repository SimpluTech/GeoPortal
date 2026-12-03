using GeoPortal.Api.Errors;
using Microsoft.AspNetCore.Http.Features;
using GeoPortal.Application.Interfaces;
using GeoPortal.Application.Options;
using GeoPortal.Infrastructure.Data;
using GeoPortal.Infrastructure.Services;
using GeoPortal.Infrastructure.Storage;

var builder = WebApplication.CreateBuilder(args);

var uploads = builder.Configuration.GetSection("Uploads");
var uploadOptions = new UploadOptions();
uploadOptions.MaxFileBytes = uploads.GetValue<long?>("MaxFileBytes") ?? uploadOptions.MaxFileBytes;
uploadOptions.AllowedExtensions = uploads.GetSection("AllowedExtensions").Get<string[]>() ?? uploadOptions.AllowedExtensions;
if (uploadOptions.MaxFileBytes <= 0 ||
    uploadOptions.MaxFileBytes > long.MaxValue - UploadOptions.MultipartOverheadBytes ||
    uploadOptions.AllowedExtensions.Length == 0 ||
    uploadOptions.AllowedExtensions.Any(extension => extension is null || extension.Length is < 2 or > 11 ||
        extension[0] != '.' || !extension[1..].All(char.IsAsciiLetterOrDigit)))
{
    throw new InvalidOperationException("Configure a positive upload size and at least one valid extension under Uploads.");
}

builder.Services.AddSingleton(uploadOptions);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = uploadOptions.MaxRequestBytes);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = uploadOptions.MaxRequestBytes);
builder.Services.AddProblemDetails();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
    options.InvalidModelStateResponseFactory = ApiErrors.InvalidModel);

builder.Services.AddOpenApi();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddScoped<IProjectService, ProjectService>();

builder.Services.AddScoped<IUploadedFileService, UploadedFileService>();

builder.Services.AddScoped<IConversionJobService, ConversionJobService>();

builder.Services.AddGeoPortalStorage(builder.Configuration);

builder.Services.AddGeoPortalDatabase(
    builder.Configuration.GetConnectionString("DefaultConnection"));

var app = builder.Build();

app.Use(ApiErrors.HandleAsync);
app.UseStatusCodePages(async statusContext =>
    await Results.Problem(statusCode: statusContext.HttpContext.Response.StatusCode)
        .ExecuteAsync(statusContext.HttpContext));

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();