namespace GeoPortal.Application.Dtos.ConversionJobs;

public class CreateConversionJobDto
{
    public Guid UploadedFileId { get; set; }

    public string TargetFormat { get; set; } = string.Empty;
}