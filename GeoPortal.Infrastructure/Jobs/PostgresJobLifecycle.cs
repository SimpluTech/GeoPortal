using System.Data;
using System.Text.RegularExpressions;
using GeoPortal.Application.Interfaces;
using GeoPortal.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace GeoPortal.Infrastructure.Jobs;

internal sealed partial class PostgresJobLifecycle(
    GeoPortalDbContext context, IOptions<JobClaimOptions> options, ILogger<PostgresJobLifecycle> logger)
    : IConversionJobLifecycle
{
    private enum Change { Renew, Complete, Fail, Retry, Recover }

    private const string Projection = """
        job."Id", job."Status", job."AttemptCount", job."UpdatedAt", job."LeaseToken",
        job."LeaseExpiresAt", job."NextAttemptAt", job."FinishedAt", job."FailureCode", job."OutputFilePath"
        """;

    private const string Update = """
        WITH now AS MATERIALIZED (SELECT clock_timestamp() AS utc)
        UPDATE "ConversionJobs" AS job SET
            "Status" = CASE WHEN @change = 0 THEN 2 WHEN @change = 1 THEN 3
                WHEN @change = 2 OR job."AttemptCount" >= @limit THEN 4 ELSE 1 END,
            "LeaseToken" = CASE WHEN @change = 0 THEN job."LeaseToken" END,
            "LeaseExpiresAt" = CASE WHEN @change = 0 THEN now.utc + @lease * interval '1 second' END,
            "NextAttemptAt" = CASE WHEN @change IN (3, 4) AND job."AttemptCount" < @limit THEN
                now.utc + ((CASE WHEN job."AttemptCount" <= 1 THEN @first ELSE @later END) +
                    (get_byte(uuid_send(job."Id"), 14) * 256 + get_byte(uuid_send(job."Id"), 15))
                        % (@jitter + 1)) * interval '1 millisecond' END,
            "FinishedAt" = CASE WHEN @change IN (1, 2) OR
                (@change IN (3, 4) AND job."AttemptCount" >= @limit) THEN now.utc
                WHEN @change = 0 THEN job."FinishedAt" END,
            "FailureCode" = CASE WHEN @change = 0 THEN job."FailureCode"
                WHEN @change = 1 THEN NULL
                WHEN @change IN (3, 4) AND job."AttemptCount" >= @limit THEN 'attempts_exhausted'
                ELSE NULLIF(@reason, '') END,
            "OutputFilePath" = CASE WHEN @change = 1 AND @output <> '' THEN @output ELSE job."OutputFilePath" END,
            "UpdatedAt" = GREATEST(now.utc, job."UpdatedAt" + interval '1 microsecond')
        FROM now
        WHERE job."Id" = ANY(@ids) AND job."Status" = 2 AND
            ((@change = 4 AND job."LeaseExpiresAt" <= now.utc) OR
             (@change <> 4 AND job."LeaseToken" = @token AND job."LeaseExpiresAt" > now.utc))
        RETURNING
        """;

    public Task<JobTransitionOutcome> RenewAsync(JobOwnership owner, CancellationToken cancellationToken) =>
        TransitionAsync(Change.Renew, owner, "", cancellationToken);

    public Task<JobTransitionOutcome> CompleteAsync(JobOwnership owner, CancellationToken cancellationToken,
        PrivateJobOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (output.Owner != owner)
            throw new ArgumentException("Output belongs to a different attempt.", nameof(output));
        return TransitionAsync(Change.Complete, owner, "", cancellationToken, output);
    }

    public Task<JobTransitionOutcome> CompleteSyntheticAsync(JobOwnership owner, CancellationToken cancellationToken) =>
        TransitionAsync(Change.Complete, owner, "", cancellationToken);

    public Task<JobTransitionOutcome> FailAsync(JobOwnership owner, string failureCode, CancellationToken cancellationToken) =>
        TransitionAsync(Change.Fail, owner, ValidateCode(failureCode), cancellationToken);

    public Task<JobTransitionOutcome> RetryAsync(JobOwnership owner, string failureCode, CancellationToken cancellationToken) =>
        TransitionAsync(Change.Retry, owner, ValidateCode(failureCode), cancellationToken);

    public Task<JobRecoveryResult> RecoverAsync(CancellationToken cancellationToken) =>
        ApplyAsync(Change.Recover, default, "lease_expired", cancellationToken);

    private async Task<JobTransitionOutcome> TransitionAsync(Change change, JobOwnership owner, string code,
        CancellationToken cancellationToken, PrivateJobOutput? output = null) =>
        (await ApplyAsync(change, owner, code, cancellationToken, output)).Outcome;

    private async Task<JobRecoveryResult> ApplyAsync(Change change, JobOwnership owner, string code,
        CancellationToken caller, PrivateJobOutput? output = null)
    {
        var settings = options.Value;
        var timeout = TimeSpan.FromMilliseconds(settings.OperationTimeoutMilliseconds);
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(caller);
        operation.CancelAfter(timeout);
        var token = operation.Token;
        var candidates = new List<ResultRow>();
        var acknowledged = false;
        try
        {
            await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            var connection = (NpgsqlConnection)context.Database.GetDbConnection();
            var dbTransaction = (NpgsqlTransaction)transaction.GetDbTransaction();
            var ids = await LockAsync(change, owner, settings.RecoveryBatchSize, connection, dbTransaction, token);
            if (ids.Length == 0)
                return new(change == Change.Recover ? JobTransitionOutcome.Applied : JobTransitionOutcome.LostOwnership, 0);

            await using (var command = new NpgsqlCommand(Update + " " + Projection, connection, dbTransaction))
            {
                command.Parameters.AddWithValue("ids", ids);
                command.Parameters.AddWithValue("token", owner.LeaseToken);
                command.Parameters.AddWithValue("change", (int)change);
                command.Parameters.AddWithValue("reason", code);
                command.Parameters.AddWithValue("output", output?.Key ?? "");
                command.Parameters.AddWithValue("limit", settings.MaximumAttempts);
                command.Parameters.AddWithValue("lease", settings.LeaseSeconds);
                command.Parameters.AddWithValue("first", settings.FirstRetryMilliseconds);
                command.Parameters.AddWithValue("later", settings.LaterRetryMilliseconds);
                command.Parameters.AddWithValue("jitter", settings.RetryJitterMilliseconds);
                await using var reader = await command.ExecuteReaderAsync(token);
                while (await reader.ReadAsync(token))
                    candidates.Add(Read(reader));
            }
            if (candidates.Count == 0)
                return new(change == Change.Recover ? JobTransitionOutcome.Applied : JobTransitionOutcome.Expired, 0);

            token.ThrowIfCancellationRequested();
            await transaction.CommitAsync(token);
            acknowledged = true;
        }
        catch (Exception error) when (IsOperational(error))
        {
            logger.LogWarning("Job change {Change} not acknowledged for {JobId} ({ErrorType})",
                change, owner.JobId, error.GetType().Name);
        }

        // A renewed lease must still be live when confirmed. For other changes an
        // acknowledged commit suffices. Ambiguous writes are never repeated.
        var confirmed = acknowledged && change != Change.Renew;
        if (!confirmed && candidates.Count != 0)
        {
            using var confirmation = new CancellationTokenSource(timeout);
            confirmed = await ConfirmAsync(candidates, change == Change.Renew, confirmation.Token);
        }

        caller.ThrowIfCancellationRequested();
        return confirmed ? new(JobTransitionOutcome.Applied, candidates.Count) : new(JobTransitionOutcome.Unconfirmed, 0);
    }

    private static async Task<Guid[]> LockAsync(Change change, JobOwnership owner, int batchSize,
        NpgsqlConnection connection, NpgsqlTransaction transaction, CancellationToken token)
    {
        const string recover = """
            SELECT "Id" FROM "ConversionJobs"
            WHERE "Status" = 2 AND "LeaseExpiresAt" <= statement_timestamp()
            ORDER BY "LeaseExpiresAt", "Id" LIMIT @batch FOR UPDATE SKIP LOCKED
            """;
        const string owned = """
            SELECT "Id" FROM "ConversionJobs"
            WHERE "Id" = @id AND "Status" = 2 AND "LeaseToken" = @token FOR UPDATE
            """;
        await using var command = new NpgsqlCommand(change == Change.Recover ? recover : owned, connection, transaction);
        command.Parameters.AddWithValue("batch", batchSize);
        command.Parameters.AddWithValue("id", owner.JobId);
        command.Parameters.AddWithValue("token", owner.LeaseToken);
        await using var reader = await command.ExecuteReaderAsync(token);
        var ids = new List<Guid>();
        while (await reader.ReadAsync(token))
            ids.Add(reader.GetGuid(0));
        return ids.ToArray();
    }

    private async Task<bool> ConfirmAsync(List<ResultRow> expected, bool requireLiveLease, CancellationToken token)
    {
        try
        {
            var configured = (NpgsqlConnection)context.Database.GetDbConnection();
            await using var connection = (NpgsqlConnection)((ICloneable)configured).Clone();
            await connection.OpenAsync(token);
            await using var command = new NpgsqlCommand("SELECT " + Projection + """
                 FROM "ConversionJobs" AS job
                 WHERE job."Id" = ANY(@ids)
                   AND (NOT @live OR job."LeaseExpiresAt" > clock_timestamp())
                """, connection);
            command.Parameters.AddWithValue("ids", expected.Select(row => row.Id).ToArray());
            command.Parameters.AddWithValue("live", requireLiveLease);
            await using var reader = await command.ExecuteReaderAsync(token);
            var remaining = expected.ToHashSet();
            while (await reader.ReadAsync(token))
                if (!remaining.Remove(Read(reader)))
                    return false;
            return remaining.Count == 0;
        }
        catch (Exception error) when (IsOperational(error))
        {
            logger.LogWarning("Job change reconciliation failed ({ErrorType})", error.GetType().Name);
            return false;
        }
    }

    private static bool IsOperational(Exception exception) =>
        exception is NpgsqlException or TimeoutException or OperationCanceledException;

    private static ResultRow Read(NpgsqlDataReader reader) =>
        new(reader.GetGuid(0), reader.GetInt32(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetDateTime(3),
            reader.IsDBNull(4) ? null : reader.GetGuid(4),
            reader.IsDBNull(5) ? null : reader.GetDateTime(5),
            reader.IsDBNull(6) ? null : reader.GetDateTime(6),
            reader.IsDBNull(7) ? null : reader.GetDateTime(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9));

    private sealed record ResultRow(Guid Id, int Status, int Attempts, DateTime? UpdatedAt,
        Guid? Token, DateTime? ExpiresAt, DateTime? NextAttemptAt, DateTime? FinishedAt, string? FailureCode, string? OutputKey);

    private static string ValidateCode(string code) =>
        FailureCodePattern().IsMatch(code) ? code :
        throw new ArgumentException("Failure code must be a safe identifier.", nameof(code));

    [GeneratedRegex(@"\A[a-z][a-z0-9_]{0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex FailureCodePattern();
}
