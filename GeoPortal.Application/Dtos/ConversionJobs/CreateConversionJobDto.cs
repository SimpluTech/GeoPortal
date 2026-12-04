using System.ComponentModel.DataAnnotations;

namespace GeoPortal.Application.Dtos.ConversionJobs;

public class CreateConversionJobDto
{
    public Guid UploadedFileId { get; set; }

    [Required, StringLength(16), RegularExpression(@"\.?[a-zA-Z0-9][a-zA-Z0-9_-]*")]
    public string TargetFormat { get; set; } = string.Empty;
}