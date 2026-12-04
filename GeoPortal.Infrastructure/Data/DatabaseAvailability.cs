using Npgsql;

namespace GeoPortal.Infrastructure.Data;

public static class DatabaseAvailability
{
    public static bool IsUnavailable(Exception exception)
    {
        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is PostgresException postgres)
                return postgres.SqlState.StartsWith("08", StringComparison.Ordinal) ||
                    postgres.SqlState is "57P01" or "57P02" or "57P03" or "53300";

            if (inner is NpgsqlException { IsTransient: true })
                return true;
        }

        return false;
    }
}
