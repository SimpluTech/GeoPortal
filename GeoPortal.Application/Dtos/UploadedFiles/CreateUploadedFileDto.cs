namespace GeoPortal.Application.Dtos.UploadedFiles;

public class CreateUploadedFileDto
{
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FileExtension { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public Guid ProjectId { get; set; }
}