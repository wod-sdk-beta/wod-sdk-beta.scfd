using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content sources in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the sources.</param>
/// <param name="validator">The source's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted sources.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentSourceRepository(
    ScfdDbContext context,
    IValidator<ContentSourceEntity> validator,
    IUtcClock clock,
    ILogger<PostgresContentSourceRepository> logger)
    : PostgresUpsertRangeRepository<ContentSourceEntity, ContentSourceKey>(
            context,
            validator,
            static exception => exception.ToContentSourceError(),
            clock,
            logger),
        IContentSourceRepository
{
    private const string ConflictCheckSql =
        """
        SELECT
            coalesce(s.content_publisher_id <> i.content_publisher_id, false) AS has_new_publisher_id,
            coalesce(s.content_publisher_key <> i.content_publisher_key, false) AS has_new_publisher_key,
            coalesce(s.platform_instance_type <> i.platform_instance_type, false) AS has_new_platform,
            coalesce(s.url <> i.url, false) AS has_new_url,
            holder.id IS NOT NULL AS is_address_taken,
            count(*) OVER (PARTITION BY i.platform_instance_type, i.url) > 1 AS is_address_repeated,
            p.id IS NOT NULL AS is_publisher_stored
        FROM unnest($1, $2, $3, $4, $5) WITH ORDINALITY
            AS i (key, content_publisher_id, content_publisher_key, platform_instance_type, url, position)
        LEFT JOIN scfd.content_sources s ON s.key = i.key
        LEFT JOIN scfd.content_sources holder
            ON holder.platform_instance_type = i.platform_instance_type
            AND holder.url = i.url
            AND holder.key <> i.key
        LEFT JOIN scfd.content_publishers p
            ON p.id = i.content_publisher_id
            AND p.key = i.content_publisher_key
        ORDER BY i.position
        """;

    private const string UpsertSql =
        """
        INSERT INTO scfd.content_sources AS stored
            (id, key, content_publisher_id, content_publisher_key, platform_instance_type, url,
             name, read_method, created_at, updated_at)
        SELECT i.id, i.key, i.content_publisher_id, i.content_publisher_key, i.platform_instance_type, i.url,
            i.name, i.read_method, $9, $9
        FROM unnest($1, $2, $3, $4, $5, $6, $7, $8) WITH ORDINALITY
            AS i (id, key, content_publisher_id, content_publisher_key, platform_instance_type, url,
                  name, read_method, position)
        ORDER BY i.position
        ON CONFLICT (key) DO UPDATE
        SET name = EXCLUDED.name, read_method = EXCLUDED.read_method,
            updated_at = EXCLUDED.updated_at
        WHERE (stored.content_publisher_id, stored.content_publisher_key, stored.platform_instance_type, stored.url)
                = (EXCLUDED.content_publisher_id, EXCLUDED.content_publisher_key, EXCLUDED.platform_instance_type,
                   EXCLUDED.url)
            AND (stored.name, stored.read_method)
                IS DISTINCT FROM (EXCLUDED.name, EXCLUDED.read_method)
        RETURNING stored.id, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.content_publisher_id, s.content_publisher_key, s.platform_instance_type, s.url,
             s.name, s.read_method)
                IS NOT DISTINCT FROM (i.content_publisher_id, i.content_publisher_key, i.platform_instance_type, i.url,
                                      i.name, i.read_method) AS is_current
        FROM unnest($1, $2, $3, $4, $5, $6, $7) WITH ORDINALITY
            AS i (key, content_publisher_id, content_publisher_key, platform_instance_type, url,
                  name, read_method, position)
        LEFT JOIN scfd.content_sources s ON s.key = i.key
        ORDER BY i.position
        """;

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildConflictCheckCommand(IReadOnlyList<ContentSourceEntity> rows)
    {
        return BuildCommand(
            ConflictCheckSql,
            [BuildColumnParameter(rows, static row => row.Key.Value), .. BuildIdentityParameters(rows)]);
    }

    /// <inheritdoc />
    protected override AppError? ValidateConflict(ContentSourceEntity row, NpgsqlDataReader reader)
    {
        List<string> changed = [];
        if (reader.GetBoolean(0))
            changed.Add(nameof(row.ContentPublisherId));
        if (reader.GetBoolean(1))
            changed.Add(nameof(row.ContentPublisherKey));
        if (reader.GetBoolean(2))
            changed.Add(nameof(row.PlatformInstanceType));
        if (reader.GetBoolean(3))
            changed.Add(nameof(row.Url));
        if (changed.Count > 0)
            return ContentSourceSyncErrors.ImmutableFieldsChanged(row.Key.Value, changed);

        if (reader.GetBoolean(4))
            return RegistrationErrors.ContentSourceAddressTaken(row.PlatformInstanceType, row.Url.AbsoluteUri);
        if (reader.GetBoolean(5))
            return ContentSourceSyncErrors.AddressRepeated(
                row.Key.Value, row.PlatformInstanceType, row.Url.AbsoluteUri);

        return reader.GetBoolean(6)
            ? null
            : ContentSourceSyncErrors.PublisherNotStored(row.Key.Value, row.ContentPublisherKey.Value);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildUpsertCommand(
        IReadOnlyList<ContentSourceEntity> rows,
        DateTimeOffset now)
    {
        return BuildCommand(
            UpsertSql,
            [
                BuildColumnParameter(rows, static row => row.Id),
                BuildColumnParameter(rows, static row => row.Key.Value),
                .. BuildIdentityParameters(rows),
                .. BuildMutableValueParameters(rows),
                new NpgsqlParameter<DateTimeOffset> { TypedValue = now },
            ]);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildReadbackCommand(IReadOnlyList<ContentSourceEntity> rows)
    {
        return BuildCommand(
            ReadbackSql,
            [
                BuildColumnParameter(rows, static row => row.Key.Value),
                .. BuildIdentityParameters(rows),
                .. BuildMutableValueParameters(rows),
            ]);
    }

    /// <summary>Binds the columns no upsert may change, in the order every command lists them.</summary>
    private static NpgsqlParameter[] BuildIdentityParameters(IReadOnlyList<ContentSourceEntity> rows)
    {
        return
        [
            BuildColumnParameter(rows, static row => row.ContentPublisherId),
            BuildColumnParameter(rows, static row => row.ContentPublisherKey.Value),
            BuildColumnParameter(rows, static row => row.PlatformInstanceType),
            BuildColumnParameter(rows, static row => row.Url.AbsoluteUri),
        ];
    }

    /// <summary>Binds the columns an upsert writes, in the order every command lists them.</summary>
    private static NpgsqlParameter[] BuildMutableValueParameters(IReadOnlyList<ContentSourceEntity> rows)
    {
        return
        [
            BuildColumnParameter(rows, static row => row.Name),
            BuildColumnParameter(rows, static row => row.ReadMethod),
        ];
    }
}
