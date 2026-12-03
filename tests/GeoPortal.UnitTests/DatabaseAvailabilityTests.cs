using GeoPortal.Infrastructure.Data;
using Npgsql;

namespace GeoPortal.UnitTests;

public sealed class DatabaseAvailabilityTests
{
    [Theory]
    [InlineData("08006", true)]
    [InlineData("57P01", true)]
    [InlineData("57P02", true)]
    [InlineData("57P03", true)]
    [InlineData("53300", true)]
    [InlineData("23503", false)]
    [InlineData("23505", false)]
    [InlineData("57014", false)]
    [InlineData("40001", false)]
    public void Classifies_wrapped_postgresql_errors(string sqlState, bool unavailable)
    {
        var postgres = new PostgresException("Synthetic", "ERROR", "ERROR", sqlState);
        Assert.Equal(unavailable, DatabaseAvailability.IsUnavailable(new InvalidOperationException("Wrapper", postgres)));
    }

    [Fact]
    public void Classifies_transport_failures_but_not_cancellation_or_unexpected_errors()
    {
        Assert.True(DatabaseAvailability.IsUnavailable(new NpgsqlException("Transport", new IOException())));
        Assert.True(DatabaseAvailability.IsUnavailable(new NpgsqlException("Timeout", new TimeoutException())));
        Assert.False(DatabaseAvailability.IsUnavailable(new OperationCanceledException()));
        Assert.False(DatabaseAvailability.IsUnavailable(new NpgsqlException("Cancelled", new OperationCanceledException())));
        Assert.False(DatabaseAvailability.IsUnavailable(new InvalidOperationException()));
    }
}
