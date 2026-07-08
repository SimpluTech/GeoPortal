using Microsoft.AspNetCore.Http;

namespace GeoPortal.Api.Models;

public class UploadFileRequest
{
    public Guid ProjectId { get; set; }

    public IFormFile File { get; set; } = null!;
}