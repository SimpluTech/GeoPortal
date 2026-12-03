using System.ComponentModel.DataAnnotations;

namespace GeoPortal.Api.Models;

public sealed class CreateCustomerRequest
{
    [Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(254), EmailAddress]
    public string Email { get; set; } = string.Empty;
}
