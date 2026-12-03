using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GeoPortal.Infrastructure.Data;

public static class DatabaseRegistration
{
    public static IServiceCollection AddGeoPortalDatabase(
        this IServiceCollection services, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Configure ConnectionStrings:DefaultConnection for the GeoPortal PostgreSQL database.");
        }

        return services.AddDbContext<GeoPortalDbContext>(options =>
            options.UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite()));
    }
}
