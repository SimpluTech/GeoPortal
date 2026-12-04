using System.ComponentModel.DataAnnotations;

namespace GeoPortal.Application.Dtos.Projects;

public class CreateProjectDto
{
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;
    [StringLength(2000)]
    public string? Description { get; set; }
    public Guid CustomerId { get; set; }
}