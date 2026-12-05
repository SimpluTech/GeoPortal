namespace GeoPortal.Application.Dtos.Customers;

public sealed record CustomerResponseDto(
    Guid Id, string Name, string Email, DateTime CreatedAt, DateTime? UpdatedAt)
{
    // Preserve the existing JSON collections without exposing related entities.
    public object[] Projects => [];
    public object[] Licences => [];
}
