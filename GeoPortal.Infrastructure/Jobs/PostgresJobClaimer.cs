using System.Data;
using GeoPortal.Application.Dtos.ConversionJobs;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GeoPortal.Infrastructure.Jobs;

internal sealed class PostgresJobClaimer(
    GeoPortalDbContext context,
    IOptions<JobClaimOptions> options,
    ILogger<PostgresJobClaimer> logger) : IConversionJobClaimer
{
    private const int CommandTimeoutSeconds = 5;

    // Kinds outside the opted-in set are excluded before locking. The default set is synthetic only (Kind 0).
    private const string ClaimSql = """
        WITH candidate AS (
            SELECT "Id"
            FROM "ConversionJobs"
            WHERE "Status" = 1
              AND "Kind" = ANY(@kinds)
              AND "AttemptCount" < @attemptLimit
              AND COALESCE("NextAttemptAt", "CreatedAt") <= statement_timestamp()
            ORDER BY COALESCE("NextAttemptAt", "CreatedAt"), "CreatedAt", "Id"
            LIMIT 1
            FOR UPDATE SKIP LOCKED
        )
        UPDATE "ConversionJobs" AS job
        SET "Status" = 2,
            "AttemptCount" = job."AttemptCount" + 1,
            "LeaseToken" = @token,
            "LeaseExpiresAt" = clock_timestamp() + make_interval(secs => @leaseSeconds),
            "NextAttemptAt" = NULL,
            "UpdatedAt" = clock_timestamp()
        FROM candidate
        WHERE job."Id" = candidate."Id"
        RETURNING job."Id", job."UploadedFileId", job."SourceFormat", job."TargetFormat",
                  job."AttemptCount", job."LeaseToken", job."LeaseExpiresAt", job."Kind"
        """;

    public async Task<ConversionJobClaim?> TryClaimAsync(CancellationToken cancellationToken)
    {
        var (claim, commitFailure) = await ClaimAsync(cancellationToken);
        if (claim is null)
            return null;

        if (commitFailure is not null)
        {
            logger.LogWarning("Claim commit unconfirmed for job {JobId} ({ErrorType})",
                claim.JobId, commitFailure.GetType().Name);
        }

        // Check durable ownership on a new connection after the transaction is disposed,
        // including after an acknowledgement failure or a delayed commit.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(CommandTimeoutSeconds));
        var confirmed = await ConfirmAsync(claim, deadline.Token);
        cancellationToken.ThrowIfCancellationRequested();
        return confirmed ? claim : null;
    }

    private async Task<(ConversionJobClaim? Claim, Exception? CommitFailure)> ClaimAsync(
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);
        var connection = (NpgsqlConnection)context.Database.GetDbConnection();
        await using var command = new NpgsqlCommand(ClaimSql, connection,
            (NpgsqlTransaction)transaction.GetDbTransaction()) { CommandTimeout = CommandTimeoutSeconds };
        command.Parameters.AddWithValue("attemptLimit", options.Value.MaximumAttempts);
        command.Parameters.AddWithValue("kinds", options.Value.ClaimGeoJsonDxf ? new[] { 0, 1 } : new[] { 0 });
        command.Parameters.AddWithValue("leaseSeconds", options.Value.LeaseSeconds);
        command.Parameters.AddWithValue("token", Guid.NewGuid());

        ConversionJobClaim claim;
        await using (var row = await command.ExecuteReaderAsync(CommandBehavior.SingleRow, cancellationToken))
        {
            if (!await row.ReadAsync(cancellationToken))
                return (null, null);

            claim = new ConversionJobClaim(row.GetGuid(0), row.GetGuid(1), row.GetString(2), row.GetString(3),
                row.GetInt32(4), row.GetGuid(5), row.GetDateTime(6), (GeoPortal.Domain.Enums.ConversionJobKind)row.GetInt32(7));
        }

        cancellationToken.ThrowIfCancellationRequested();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(CommandTimeoutSeconds));
        try
        {
            await transaction.CommitAsync(deadline.Token);
            return (claim, null);
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or OperationCanceledException)
        {
            return (claim, exception);
        }
    }

    private async Task<bool> ConfirmAsync(ConversionJobClaim claim, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM "ConversionJobs"
                WHERE "Id" = @id AND "Status" = 2 AND "LeaseToken" = @token
                  AND "LeaseExpiresAt" > clock_timestamp())
            """;
        try
        {
            // Use the configured data source even if the public connection string omits credentials.
            var configuredConnection = (NpgsqlConnection)context.Database.GetDbConnection();
            await using var connection = (NpgsqlConnection)((ICloneable)configuredConnection).Clone();
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = CommandTimeoutSeconds };
            command.Parameters.AddWithValue("id", claim.JobId);
            command.Parameters.AddWithValue("token", claim.LeaseToken);
            return await command.ExecuteScalarAsync(cancellationToken) is true;
        }
        catch (Exception exception) when (exception is NpgsqlException or TimeoutException or OperationCanceledException)
        {
            logger.LogWarning("Claim ownership could not be confirmed for job {JobId} ({ErrorType}, {SqlState}, {InnerType})",
                claim.JobId, exception.GetType().Name, (exception as PostgresException)?.SqlState,
                exception.InnerException?.GetType().Name);
            return false;
        }
    }
}
