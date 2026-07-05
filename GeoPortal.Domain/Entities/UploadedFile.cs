using GeoPortal.Domain.Common;
using GeoPortal.Domain.Enums;

namespace GeoPortal.Domain.Entities;

public class UploadedFile : BaseEntity
{
    public string OriginalFileName { get; set; } = string.Empty;

    public string StoredFileName { get; set; } = string.Empty;

    public string FilePath { get; set; } = string.Empty;

    public string FileExtension { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }

    public UploadedFileStatus Status { get; set; } = UploadedFileStatus.Uploaded;

    public Guid ProjectId { get; set; }

    public Project? Project { get; set; }

    public ICollection<ConversionJob> ConversionJobs { get; set; } = new List<ConversionJob>();
}