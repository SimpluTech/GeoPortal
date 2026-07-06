using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddOpenApi();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddScoped<IProjectService, ProjectService>();

builder.Services.AddScoped<IUploadedFileService, UploadedFileService>();

builder.Services.AddScoped<IConversionJobService, ConversionJobService>();

builder.Services.AddDbContext<GeoPortalDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

var app = builder.Build();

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