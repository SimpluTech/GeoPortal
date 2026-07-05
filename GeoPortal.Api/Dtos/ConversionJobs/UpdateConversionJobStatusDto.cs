using GeoPortal.Domain.Enums;

namespace GeoPortal.Api.Dtos.ConversionJobs;

public class UpdateConversionJobStatusDto
{
    public ConversionJobStatus Status { get; set; }

    public string? OutputFilePath { get; set; }

    public string? ErrorMessage { get; set; }
}