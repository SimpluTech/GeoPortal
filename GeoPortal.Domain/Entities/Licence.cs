using GeoPortal.Domain.Common;

namespace GeoPortal.Domain.Entities;

public class Licence : BaseEntity
{
    public string LicenceKey { get; set; } = string.Empty;

    public DateTime ExpiryDate { get; set; }

    public int MonthlyConversionLimit { get; set; }

    public bool IsActive { get; set; } = true;

    public Guid CustomerId { get; set; }

    public Customer? Customer { get; set; }
}