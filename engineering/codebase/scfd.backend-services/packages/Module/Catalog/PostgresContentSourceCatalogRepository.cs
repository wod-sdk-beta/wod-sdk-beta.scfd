using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Represents the instance's record of one catalog entry.</summary>
/// <param name="Key">The entry's key.</param>
/// <param name="IsTurnedOn">Whether the entry is on.</param>
/// <param name="UpdatedAtUtc">When the record last changed (UTC).</param>
/// <param name="UpdatedBy">Who changed it: an Identity subject or a marker such as <c>setup</c>.</param>
public sealed record CatalogRecord(
    string Key,
    bool IsTurnedOn,
    DateTimeOffset UpdatedAtUtc,
    string UpdatedBy);

/// <summary>Reads and writes <c>scfd.catalog_sources</c> and <c>scfd.content_source_settings.catalog_key</c>.</summary>
/// <remarks>A switch takes the scheduler's advisory lock, so it cannot race a queued run.</remarks>
/// <param name="dataSource">The module's keyed data source.</param>
/// <param name="clock">The clock the records are stamped with.</param>
public sealed class PostgresContentSourceCatalogRepository([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource dataSource, IUtcClock clock)
    : IContentSourceCatalogRecords
{
    /// <summary>Reads every record by entry key.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<IReadOnlyDictionary<string, CatalogRecord>> GetAllRecordsAsync(CancellationToken cancellationToken = default)
    {
        var records = new Dictionary<string, CatalogRecord>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.Command(null, "SELECT key,is_turned_on,updated_at,updated_by FROM scfd.catalog_sources");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            records[reader.GetString(0)] = new CatalogRecord(reader.GetString(0), reader.GetBoolean(1), reader.GetFieldValue<DateTimeOffset>(2), reader.GetString(3));

        return records;
    }

    /// <summary>Reads the stored sources that carry an entry key, by key.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<CatalogContentSourceRef>>> StampedContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        var stamped = new Dictionary<string, List<CatalogContentSourceRef>>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.Command(null, """
            SELECT s.catalog_key,s.content_source_id,c.name
            FROM scfd.content_source_settings s JOIN scfd.content_sources c ON c.id=s.content_source_id WHERE s.catalog_key IS NOT NULL ORDER BY s.catalog_key,c.platform_instance_type::text,c.key,s.content_source_id
            """);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            if (!stamped.TryGetValue(reader.GetString(0), out var list))
                stamped[reader.GetString(0)] = list = [];
            list.Add(new CatalogContentSourceRef { ContentSourceId = reader.GetGuid(1), Name = reader.GetString(2) });
        }

        return stamped.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<CatalogContentSourceRef>)pair.Value, StringComparer.Ordinal);
    }

    /// <summary>Writes an entry's record under the scheduler lock; an unchanged value keeps its stamp.</summary>
    /// <param name="key">The entry's key.</param>
    /// <param name="isTurnedOn">Whether the entry is on.</param>
    /// <param name="updatedBy">Who switches it.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task SetAsync(
        string key,
        bool isTurnedOn,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, cancellationToken);
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by) VALUES(@key,@on,@now,@by)
            ON CONFLICT(key) DO UPDATE SET is_turned_on=EXCLUDED.is_turned_on,updated_at=EXCLUDED.updated_at,updated_by=EXCLUDED.updated_by
            WHERE scfd.catalog_sources.is_turned_on IS DISTINCT FROM EXCLUDED.is_turned_on
            """, cancellationToken, ("key", key), ("on", isTurnedOn), ("now", clock.UtcNow), ("by", updatedBy));
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>Stamps an entry's key on the sources that carry none; a source already stamped keeps its key.</summary>
    /// <param name="key">The entry's key.</param>
    /// <param name="contentSourceIds">The sources.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task StampRangeAsync(
        string key,
        IReadOnlyCollection<Guid> contentSourceIds,
        CancellationToken cancellationToken = default)
    {
        if (contentSourceIds.Count == 0)
            return;

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await connection.ExecuteAsync(null, "UPDATE scfd.content_source_settings SET catalog_key=@key,updated_at=@now WHERE content_source_id=ANY(@ids) AND catalog_key IS NULL",
            cancellationToken, ("key", key), ("ids", contentSourceIds.ToArray()), ("now", clock.UtcNow));
    }

    /// <summary>The <c>updated_by</c> of the <c>off</c> record written for a key no catalog offers.</summary>
    internal const string UpdatedByUnregistered = "unregistered";

    /// <summary>Writes an <c>off</c> record by <c>unregistered</c> for an accepted source's unoffered key.</summary>
    /// <param name="offeredKeys">The keys of every entry the registered catalogs offer.</param>
    /// <param name="acceptedContentSourceIds">The sources the sync accepted; other sources' keys get no record.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>How many records it wrote.</returns>
    public async Task<int> RecordUnregisteredAsync(
        IReadOnlySet<string> offeredKeys,
        IReadOnlyCollection<Guid> acceptedContentSourceIds,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, cancellationToken);
        int written = await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by)
            SELECT DISTINCT s.catalog_key,false,@now,@by FROM scfd.content_source_settings s
            WHERE s.catalog_key IS NOT NULL AND NOT s.catalog_key=ANY(@offered) AND s.content_source_id=ANY(@accepted)
            ON CONFLICT(key) DO NOTHING
            """, cancellationToken, ("now", clock.UtcNow), ("by", UpdatedByUnregistered), ("offered", offeredKeys.ToArray()),
            ("accepted", acceptedContentSourceIds.ToArray()));
        await transaction.CommitAsync(cancellationToken);

        return written;
    }

    /// <summary>Writes an <c>on</c> record by <c>existing</c> for an accepted source's key that has none.</summary>
    /// <param name="acceptedContentSourceIds">The sources the sync accepted; other sources' keys get no record.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>How many records it wrote.</returns>
    public async Task<int> RecordExistingAsync(IReadOnlyCollection<Guid> acceptedContentSourceIds, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        return await connection.ExecuteAsync(null, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by)
            SELECT DISTINCT s.catalog_key,true,@now,@by FROM scfd.content_source_settings s
            WHERE s.catalog_key IS NOT NULL AND s.content_source_id=ANY(@accepted)
            ON CONFLICT(key) DO NOTHING
            """, cancellationToken, ("now", clock.UtcNow), ("by", ContentSourceCatalogConstants.UpdatedByExisting),
            ("accepted", acceptedContentSourceIds.ToArray()));
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<string>> OffKeysAsync(CancellationToken cancellationToken = default)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = connection.Command(null, "SELECT key FROM scfd.catalog_sources WHERE NOT is_turned_on");
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            keys.Add(reader.GetString(0));

        return keys;
    }

    /// <inheritdoc />
    public async Task RecordSetUpAsync(
        string entryKey,
        IReadOnlyCollection<Guid> contentSourceIds,
        bool overrideOff,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.ExecuteAsync(transaction, AdvisoryLocks.LockScheduler, cancellationToken);
        if (contentSourceIds.Count > 0)
            await connection.ExecuteAsync(transaction, "UPDATE scfd.content_source_settings SET catalog_key=@key,updated_at=@now WHERE content_source_id=ANY(@ids) AND catalog_key IS NULL",
                cancellationToken, ("key", entryKey), ("ids", contentSourceIds.ToArray()), ("now", clock.UtcNow));
        await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_at,updated_by) VALUES(@key,true,@now,@by)
            ON CONFLICT(key) DO UPDATE SET is_turned_on=true,updated_at=EXCLUDED.updated_at,updated_by=EXCLUDED.updated_by
            WHERE @override AND NOT scfd.catalog_sources.is_turned_on
            """, cancellationToken, ("key", entryKey), ("now", clock.UtcNow), ("by", ContentSourceCatalogConstants.UpdatedBySetup), ("override", overrideOff));
        await transaction.CommitAsync(cancellationToken);
    }
}
