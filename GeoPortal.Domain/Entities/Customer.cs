using GeoPortal.Domain.Common;
using System.ComponentModel;

namespace GeoPortal.Domain.Entities;

public class Customer : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public ICollection<Project> Projects { get; set; } = new List<Project>();

    public ICollection<Licence> Licences { get; set; } = new List<Licence>();
}