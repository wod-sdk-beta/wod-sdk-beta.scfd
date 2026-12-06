using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Represents the instance's record of one catalog entry.</summary>
/// <param name="Key">The entry's key.</param>
/// <param name="IsTurnedOn">Whether the entry is on.</param>
/// <param name="UpdatedAtUtc">When the record last changed (UTC).</param>
/// <param name="UpdatedBy">Who changed it: an Identity subject, <c>operator-key</c>, <c>setup</c> or <c>existing</c>.</param>
public sealed record CatalogRecord(string Key, bool IsTurnedOn, DateTimeOffset UpdatedAtUtc, string UpdatedBy);

/// <summary>Reads and writes <c>scfd.catalog_sources</c> and the <c>catalog_key</c> of <c>scfd.post_sources</c>: the instance's choice
/// of which registered sources it uses.</summary>
/// <remarks>Every write that turns an entry on or off takes the scheduler's advisory lock, the one a source's master pause takes, so a
/// switch cannot race a run being queued.</remarks>
/// <param name="dataSource">The module's keyed data source.</param>
/// <param name="clock">The clock the records are stamped with.</param>
public sealed class PostgresPostSourceCatalogRepository([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource, TimeProvider clock)
    : IPostSourceCatalogRecords
{
    private const string SchedulerLock = "SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))";

    /// <summary>Reads every record by entry key.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<IReadOnlyDictionary<string, CatalogRecord>> ListRecordsAsync(CancellationToken cancellationToken = default)
    {
        var records = new Dictionary<string, CatalogRecord>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = PostSql.Command(connection, null, "SELECT key,is_turned_on,updated_at,updated_by FROM scfd.catalog_sources");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            records[reader.GetString(0)] = new CatalogRecord(reader.GetString(0), reader.GetBoolean(1), reader.GetFieldValue<DateTimeOffset>(2), reader.GetString(3));

        return records;
    }

    /// <summary>Reads the stored sources that carry an entry key, by key, across containers.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<CatalogPostSourceRef>>> StampedPostSourcesAsync(CancellationToken cancellationToken = default)
    {
        var stamped = new Dictionary<string, List<CatalogPostSourceRef>>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = PostSql.Command(connection, null, """
            SELECT s.catalog_key,s.id,COALESCE(s.display_name,s.handle)
            FROM scfd.post_sources s WHERE s.catalog_key IS NOT NULL ORDER BY s.catalog_key,s.family::text,s.handle,s.id
            """);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!stamped.TryGetValue(reader.GetString(0), out var list))
                stamped[reader.GetString(0)] = list = [];
            list.Add(new CatalogPostSourceRef { PostSourceId = reader.GetGuid(1), Name = reader.GetString(2) });
        }

        return stamped.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<CatalogPostSourceRef>)pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Writes an entry's record, under the scheduler lock; the record keeps its time and author when the value is unchanged.</summary>
    /// <param name="key">The entry's key.</param>
    /// <param name="isTurnedOn">Whether the entry is on.</param>
    /// <param name="updatedBy">Who switches it.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task SetAsync(string key, bool isTurnedOn, string updatedBy, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PostSql.ExecuteAsync(connection, transaction, SchedulerLock, cancellationToken);
        await PostSql.ExecuteAsync(connection, transaction, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by) VALUES(@key,@on,@now,@by)
            ON CONFLICT(key) DO UPDATE SET is_turned_on=EXCLUDED.is_turned_on,updated_at=EXCLUDED.updated_at,updated_by=EXCLUDED.updated_by
            WHERE scfd.catalog_sources.is_turned_on IS DISTINCT FROM EXCLUDED.is_turned_on
            """, cancellationToken, ("key", key), ("on", isTurnedOn), ("now", clock.GetUtcNow()), ("by", updatedBy));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Stamps an entry's key on the sources that carry none; a source already stamped keeps its key.</summary>
    /// <param name="key">The entry's key.</param>
    /// <param name="postSourceIds">The sources.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task StampAsync(string key, IReadOnlyCollection<Guid> postSourceIds, CancellationToken cancellationToken = default)
    {
        if (postSourceIds.Count == 0)
            return;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await PostSql.ExecuteAsync(connection, null, "UPDATE scfd.post_sources SET catalog_key=@key,updated_at=@now WHERE id=ANY(@ids) AND catalog_key IS NULL",
            cancellationToken, ("key", key), ("ids", postSourceIds.ToArray()), ("now", clock.GetUtcNow()));
    }

    /// <summary>Writes an <c>on</c> record, changed by <c>existing</c>, for every stamped key that has none; an existing record never changes.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>How many records it wrote.</returns>
    public async Task<int> RecordExistingAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return await PostSql.ExecuteAsync(connection, null, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by)
            SELECT DISTINCT s.catalog_key,true,@now,@by FROM scfd.post_sources s WHERE s.catalog_key IS NOT NULL
            ON CONFLICT(key) DO NOTHING
            """, cancellationToken, ("now", clock.GetUtcNow()), ("by", PostSourceCatalogConstants.UpdatedByExisting));
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<string>> OffKeysAsync(CancellationToken cancellationToken = default)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = PostSql.Command(connection, null, "SELECT key FROM scfd.catalog_sources WHERE NOT is_turned_on");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            keys.Add(reader.GetString(0));

        return keys;
    }

    /// <inheritdoc />
    public async Task RecordSetUpAsync(string entryKey, IReadOnlyCollection<Guid> postSourceIds, bool overrideOff, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await PostSql.ExecuteAsync(connection, transaction, SchedulerLock, cancellationToken);
        if (postSourceIds.Count > 0)
            await PostSql.ExecuteAsync(connection, transaction, "UPDATE scfd.post_sources SET catalog_key=@key,updated_at=@now WHERE id=ANY(@ids) AND catalog_key IS NULL",
                cancellationToken, ("key", entryKey), ("ids", postSourceIds.ToArray()), ("now", clock.GetUtcNow()));
        await PostSql.ExecuteAsync(connection, transaction, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by) VALUES(@key,true,@now,@by)
            ON CONFLICT(key) DO UPDATE SET is_turned_on=true,updated_at=EXCLUDED.updated_at,updated_by=EXCLUDED.updated_by
            WHERE @override AND NOT scfd.catalog_sources.is_turned_on
            """, cancellationToken, ("key", entryKey), ("now", clock.GetUtcNow()), ("by", PostSourceCatalogConstants.UpdatedBySetup), ("override", overrideOff));
        await transaction.CommitAsync(cancellationToken);
    }
}
