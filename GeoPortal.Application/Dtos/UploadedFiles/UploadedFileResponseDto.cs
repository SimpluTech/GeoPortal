using GeoPortal.Domain.Enums;
namespace GeoPortal.Application.Dtos.UploadedFiles;

public class UploadedFileResponseDto
{
    public Guid Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string? StoredFileName { get; set; }
    public string? FilePath { get; set; }
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public UploadedFileStatus Status { get; set; }
    public Guid ProjectId { get; set; }
    public string? ProjectName { get; set; }
    public DateTime CreatedAt { get; set; }
}