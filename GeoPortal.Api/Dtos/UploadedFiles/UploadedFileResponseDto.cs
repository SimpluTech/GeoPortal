using GeoPortal.Domain.Enums;

namespace GeoPortal.Api.Dtos.UploadedFiles;

public class UploadedFileResponseDto
{
    public Guid Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public UploadedFileStatus Status { get; set; }
    public Guid ProjectId { get; set; }
    public string? ProjectName { get; set; }
    public DateTime CreatedAt { get; set; }
}