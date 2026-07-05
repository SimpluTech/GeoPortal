using GeoPortal.Domain.Common;
using GeoPortal.Domain.Enums;

namespace GeoPortal.Domain.Entities;

public class ConversionJob : BaseEntity
{
    public string SourceFormat { get; set; } = string.Empty;

    public string TargetFormat { get; set; } = string.Empty;

    public ConversionJobStatus Status { get; set; } = ConversionJobStatus.Pending;

    public string? OutputFilePath { get; set; }

    public string? ErrorMessage { get; set; }

    public Guid UploadedFileId { get; set; }

    public UploadedFile? UploadedFile { get; set; }
}