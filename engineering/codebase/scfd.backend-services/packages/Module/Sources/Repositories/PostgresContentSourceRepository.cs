using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Accesses content sources in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the sources.</param>
/// <param name="validator">The source's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted sources.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentSourceRepository(
    ScfdDbContext context,
    IValidator<ContentSourceEntity> validator,
    TimeProvider clock,
    ILogger<PostgresContentSourceRepository> logger)
    : PostgresContentUpsertRepository<ContentSourceEntity, ContentSourceKey>(context, validator, clock, logger),
        IContentSourceRepository
{
    private const string PreflightSql =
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
             name, read_method, is_registered, created_at, updated_at)
        SELECT i.id, i.key, i.content_publisher_id, i.content_publisher_key, i.platform_instance_type, i.url,
            i.name, i.read_method, i.is_registered, $10, $10
        FROM unnest($1, $2, $3, $4, $5, $6, $7, $8, $9) WITH ORDINALITY
            AS i (id, key, content_publisher_id, content_publisher_key, platform_instance_type, url,
                  name, read_method, is_registered, position)
        ORDER BY i.position
        ON CONFLICT (key) DO UPDATE
        SET name = EXCLUDED.name, read_method = EXCLUDED.read_method, is_registered = EXCLUDED.is_registered,
            updated_at = EXCLUDED.updated_at
        WHERE (stored.content_publisher_id, stored.content_publisher_key, stored.platform_instance_type, stored.url)
                = (EXCLUDED.content_publisher_id, EXCLUDED.content_publisher_key, EXCLUDED.platform_instance_type,
                   EXCLUDED.url)
            AND (stored.name, stored.read_method, stored.is_registered)
                IS DISTINCT FROM (EXCLUDED.name, EXCLUDED.read_method, EXCLUDED.is_registered)
        RETURNING stored.key, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.content_publisher_id, s.content_publisher_key, s.platform_instance_type, s.url,
             s.name, s.read_method, s.is_registered)
                IS NOT DISTINCT FROM (i.content_publisher_id, i.content_publisher_key, i.platform_instance_type, i.url,
                                      i.name, i.read_method, i.is_registered) AS is_current
        FROM unnest($1, $2, $3, $4, $5, $6, $7, $8) WITH ORDINALITY
            AS i (key, content_publisher_id, content_publisher_key, platform_instance_type, url,
                  name, read_method, is_registered, position)
        LEFT JOIN scfd.content_sources s ON s.key = i.key
        ORDER BY i.position
        """;

    /// <inheritdoc />
    protected override string TableName => ContentSourceEntityConfiguration.TableName;

    /// <inheritdoc />
    public Task<ContentSourceEntity?> GetByKeyAsync(ContentSourceKey key, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(row => row.Key == key, cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceEntity>> GetByPublisherIdAsync(Guid contentPublisherId, CancellationToken cancellationToken = default) =>
        await Rows.Where(row => row.ContentPublisherId == contentPublisherId)
            .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<Result> UpdateAsync(ContentSourceEntity entity, CancellationToken cancellationToken = default) =>
        ApplyAsync([entity], cancellationToken);

    protected override string? ChangedIdentity(ContentSourceEntity stored, ContentSourceEntity candidate)
    {
        if (stored.Key != candidate.Key)
            return nameof(candidate.Key);
        if (stored.ContentPublisherId != candidate.ContentPublisherId)
            return nameof(candidate.ContentPublisherId);
        if (stored.ContentPublisherKey != candidate.ContentPublisherKey)
            return nameof(candidate.ContentPublisherKey);
        if (stored.PlatformInstanceType != candidate.PlatformInstanceType)
            return nameof(candidate.PlatformInstanceType);
        return stored.Url.AbsoluteUri != candidate.Url.AbsoluteUri ? nameof(candidate.Url) : null;
    }

    protected override void ApplyChanges(ContentSourceEntity stored, ContentSourceEntity candidate)
    {
        stored.Name = candidate.Name;
        stored.ReadMethod = candidate.ReadMethod;
        stored.IsRegistered = candidate.IsRegistered;
        stored.UpdatedAt = candidate.UpdatedAt;
    }

    /// <inheritdoc />
    protected override RangeValidation ValidateRange(
        IReadOnlyList<ContentSourceEntity> entities,
        IValidator<ContentSourceEntity> validator,
        UpsertRangeOptions options,
        CancellationToken cancellationToken)
    {
        return ContentUpsertRangeValidator.Validate(entities, validator, options, cancellationToken);
    }

    /// <inheritdoc />
    protected override ContentSourceKey KeyOf(ContentSourceEntity row) => row.Key;

    /// <inheritdoc />
    protected override ContentSourceKey ReadKey(NpgsqlDataReader reader)
    {
        return new ContentSourceKey(reader.GetString(0));
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand PreflightCommand(IReadOnlyList<ContentSourceEntity> rows)
    {
        return Command(PreflightSql, [Column(rows, static row => row.Key.Value), .. IdentityOf(rows)]);
    }

    /// <inheritdoc />
    protected override AppError? PreflightError(ContentSourceEntity row, NpgsqlDataReader reader)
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
    protected override NpgsqlBatchCommand UpsertCommand(IReadOnlyList<ContentSourceEntity> rows, DateTimeOffset now)
    {
        return Command(
            UpsertSql,
            [
                Column(rows, static row => row.Id),
                Column(rows, static row => row.Key.Value),
                .. IdentityOf(rows),
                .. MutableValuesOf(rows),
                new NpgsqlParameter<DateTimeOffset> { TypedValue = now },
            ]);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand ReadbackCommand(IReadOnlyList<ContentSourceEntity> rows)
    {
        return Command(
            ReadbackSql,
            [Column(rows, static row => row.Key.Value), .. IdentityOf(rows), .. MutableValuesOf(rows)]);
    }

    /// <inheritdoc />
    protected override AppError? ConstraintError(PostgresException exception)
    {
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, ContentSourceEntityConfiguration.AddressConstraint) =>
                ContentSourceSyncErrors.RangeAddressTaken(),
            (PostgresErrorCodes.ForeignKeyViolation, ContentSourceEntityConfiguration.PublisherConstraint) =>
                ContentSourceSyncErrors.RangePublisherNotStored(),
            _ => null,
        };
    }

    /// <summary>Binds the columns no upsert may change, in the order every command lists them.</summary>
    private static NpgsqlParameter[] IdentityOf(IReadOnlyList<ContentSourceEntity> rows) =>
    [
        Column(rows, static row => row.ContentPublisherId),
        Column(rows, static row => row.ContentPublisherKey.Value),
        Column(rows, static row => row.PlatformInstanceType),
        Column(rows, static row => row.Url.AbsoluteUri),
    ];

    /// <summary>Binds the columns an upsert writes, in the order every command lists them.</summary>
    private static NpgsqlParameter[] MutableValuesOf(IReadOnlyList<ContentSourceEntity> rows) =>
    [
        Column(rows, static row => row.Name),
        Column(rows, static row => row.ReadMethod),
        Column(rows, static row => row.IsRegistered),
    ];
}
