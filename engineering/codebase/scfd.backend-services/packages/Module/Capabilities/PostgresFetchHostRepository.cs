using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Data.Postgres.Locks;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;

/// <summary>Exposes the store connection a host lease holds its lock on, for what its holder writes meanwhile.</summary>
internal interface IStoreHostLease
{
    /// <summary>Gets the connection that holds the lock; null when the lock is not the store's.</summary>
    NpgsqlConnection? Connection { get; }
}

/// <summary>Accesses host state for fetches, one worker per host at a time.</summary>
internal sealed class PostgresFetchHostRepository(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource,
    IUtcClock clock) : IFetchHostRepository
{
    /// <inheritdoc />
    public async Task<IFetchHostLease> AcquireAsync(string host, CancellationToken cancellationToken)
    {
        var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        AdvisoryLockLease? held = null;

        try
        {
            held = await connection.AcquireSessionLockAsync(AdvisoryLocks.FetchHost(host), cancellationToken);

            await using (var command = new NpgsqlCommand("INSERT INTO scfd.host_state(host_key,next_allowed_at,updated_at) VALUES ($1,$2,$2) ON CONFLICT DO NOTHING", connection))
            {
                command.Parameters.AddWithValue(host);
                command.Parameters.AddWithValue(clock.UtcNow);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            await using var read = new NpgsqlCommand(
                """
                SELECT next_allowed_at, retry_after_until, paused_until, pause_reason, consecutive_failures,
                       adaptive_delay_ms, min_delay_ms, crawl_delay_s, robots::text, pause_challenge_type
                FROM scfd.host_state WHERE host_key = $1
                """, connection);
            read.Parameters.AddWithValue(host);
            await using var reader = await read.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            string? reason = reader.IsDBNull(3) ? null : reader.GetString(3);
            var state = new FetchHostState
            {
                NextAllowedAt = reader.GetFieldValue<DateTimeOffset>(0),
                RetryAfterUntil = reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                PausedUntil = reader.IsDBNull(2) ? null : reader.GetFieldValue<DateTimeOffset>(2),
                PauseReason = reason,
                // The kind goes with its reason: an operator's lift clears the reason, and the next save the kind.
                PauseChallengeType = reason is null || reader.IsDBNull(9) ? null : SnakeCaseEnum<ChallengeType>.ReadStored(reader.GetString(9)),
                ConsecutiveFailures = reader.GetInt32(4),
                AdaptiveDelayMilliseconds = reader.GetInt32(5),
                MinimumDelayMilliseconds = reader.GetInt32(6),
                CrawlDelaySeconds = reader.IsDBNull(7) ? null : reader.GetInt32(7),
                Robots = StoreJson.Deserialize<Dictionary<string, RobotsAnswer>>(reader, 8, JsonOptionsConstants.Default) ?? [],
            };
            return new Lease(connection, held, clock, host, state, ToStoredRobots(state));
        }
        catch
        {
            // The lock goes first: an idle pooled connection would keep it.
            await using (connection)
            {
                if (held is not null)
                    await held.DisposeAsync();
            }

            throw;
        }
    }

    /// <summary>Returns the robots answers as the row stores them, so a save tells whether they changed.</summary>
    private static string ToStoredRobots(FetchHostState state)
    {
        return JsonSerializer.Serialize(state.Robots, JsonOptionsConstants.Default);
    }

    private sealed class Lease(
        NpgsqlConnection connection,
        AdvisoryLockLease held,
        IUtcClock clock,
        string host,
        FetchHostState state,
        string robots)
        : IFetchHostLease, IStoreHostLease
    {
        private string _robots = robots;

        /// <inheritdoc />
        public NpgsqlConnection? Connection => connection;

        /// <inheritdoc />
        public FetchHostState State { get; } = state;

        /// <inheritdoc />
        public async Task SaveAsync(CancellationToken cancellationToken)
        {
            // The robots answers are written only when they changed: most saves move the next start alone.
            string current = ToStoredRobots(State);
            await using var command = new NpgsqlCommand(
                """
                UPDATE scfd.host_state SET next_allowed_at=$2, retry_after_until=$3, paused_until=$4, pause_reason=$5,
                    consecutive_failures=$6, adaptive_delay_ms=$7, crawl_delay_s=$8, robots=COALESCE($9, robots), updated_at=$10,
                    pause_challenge_type=$11
                WHERE host_key=$1
                """, connection);
            command.Parameters.AddWithValue(host);
            command.Parameters.AddWithValue(State.NextAllowedAt);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)State.RetryAfterUntil ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)State.PausedUntil ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)State.PauseReason ?? DBNull.Value });
            command.Parameters.AddWithValue(State.ConsecutiveFailures);
            command.Parameters.AddWithValue(State.AdaptiveDelayMilliseconds);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Integer, Value = (object?)State.CrawlDelaySeconds ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Jsonb, Value = current == _robots ? DBNull.Value : current });
            command.Parameters.AddWithValue(clock.UtcNow);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)State.PauseChallengeType?.ToString() ?? DBNull.Value });
            await command.ExecuteNonQueryAsync(cancellationToken);
            _robots = current;
        }

        /// <inheritdoc />
        public async Task<ResponseValidators?> GetValidatorsAsync(string url, CancellationToken cancellationToken)
        {
            await using var command = new NpgsqlCommand("SELECT etag, last_modified, body, content_type FROM scfd.fetch_validators WHERE url=$1", connection);
            command.Parameters.AddWithValue(url);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
                return null;

            return new ResponseValidators(reader.IsDBNull(0) ? null : reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetFieldValue<DateTimeOffset>(1),
                reader.IsDBNull(2) ? null : reader.GetFieldValue<byte[]>(2), reader.IsDBNull(3) ? null : reader.GetString(3));
        }

        /// <inheritdoc />
        public async Task SaveValidatorsAsync(
            string url,
            ResponseValidators validators,
            CancellationToken cancellationToken)
        {
            await using var command = new NpgsqlCommand(
                """
                INSERT INTO scfd.fetch_validators(url, etag, last_modified, body, content_type, updated_at) VALUES ($1,$2,$3,$4,$5,$6)
                ON CONFLICT(url) DO UPDATE SET etag=EXCLUDED.etag, last_modified=EXCLUDED.last_modified,
                    body=EXCLUDED.body, content_type=EXCLUDED.content_type, updated_at=EXCLUDED.updated_at
                """, connection);
            command.Parameters.AddWithValue(url);
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)validators.ETag ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.TimestampTz, Value = (object?)validators.LastModified ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Bytea, Value = (object?)validators.Body ?? DBNull.Value });
            command.Parameters.Add(new NpgsqlParameter { NpgsqlDbType = NpgsqlDbType.Text, Value = (object?)validators.ContentType ?? DBNull.Value });
            command.Parameters.AddWithValue(clock.UtcNow);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            try
            {
                await held.DisposeAsync();
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
