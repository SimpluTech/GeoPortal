using GeoPortal.Domain.Common;

namespace GeoPortal.Domain.Entities;

public class Project : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public Guid CustomerId { get; set; }

    public Customer? Customer { get; set; }

    public ICollection<UploadedFile> UploadedFiles { get; set; } = new List<UploadedFile>();
}