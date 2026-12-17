using GeoPortal.Api;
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
uploadOptions.Validate();

builder.Services.AddSingleton(uploadOptions);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = uploadOptions.MaxRequestBytes);
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = uploadOptions.MaxRequestBytes);
builder.Services.AddProblemDetails();
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
    options.InvalidModelStateResponseFactory = ApiErrors.InvalidModel);

builder.Services.AddOpenApi();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddScoped<ICustomerService, CustomerService>();

builder.Services.AddScoped<IProjectService, ProjectService>();

builder.Services.AddScoped<IUploadedFileService, UploadedFileService>();

builder.Services.AddScoped<IConversionJobService, ConversionJobService>();

builder.Services.AddGeoPortalStorage(builder.Configuration);

builder.Services.AddGeoPortalDatabase(
    builder.Configuration.GetConnectionString("DefaultConnection"));

if (builder.Environment.IsDevelopment())
    builder.Services.AddLocalValidation();

var app = builder.Build();

app.Use(ApiErrors.HandleAsync);
app.UseStatusCodePages(async statusContext =>
    await Results.Problem(statusCode: statusContext.HttpContext.Response.StatusCode)
        .ExecuteAsync(statusContext.HttpContext));

if (app.Environment.IsDevelopment())
{
    app.UseRouting();
    app.UseCors();
    app.MapLocalValidation();
    app.MapOpenApi();

    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
