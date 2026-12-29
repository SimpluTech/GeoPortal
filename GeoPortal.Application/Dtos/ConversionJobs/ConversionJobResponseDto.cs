using GeoPortal.Domain.Enums;

namespace GeoPortal.Application.Dtos.ConversionJobs;

public class ConversionJobResponseDto
{
    public Guid Id { get; set; }

    public Guid UploadedFileId { get; set; }

    public string? UploadedFileName { get; set; }

    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<ConversionJobKind>))]
    public ConversionJobKind Kind { get; set; }

    public string SourceFormat { get; set; } = string.Empty;

    public string TargetFormat { get; set; } = string.Empty;

    public ConversionJobStatus Status { get; set; }

    public string? OutputFilePath { get; set; }

    public string? ErrorMessage { get; set; }

    public DateTime CreatedAt { get; set; }
}