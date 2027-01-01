using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;

/// <summary>Accesses content source categories in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the category root and each source's closed type.</param>
/// <param name="validator">The category's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted categories.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentSourceCategoryRepository(
    ScfdDbContext context,
    IValidator<ContentSourceCategoryEntity> validator,
    IUtcClock clock,
    ILogger<PostgresContentSourceCategoryRepository> logger)
    : PostgresUpsertRangeRepository<ContentSourceCategoryEntity, ContentSourceCategoryKey>(
            context,
            validator,
            static exception => exception.ToContentSourceCategoryError(),
            clock,
            logger),
        IContentSourceCategoryRepository
{
    // Routes may move between members of one range, so only the commit decides whether they are unique.
    private const string ConflictCheckSql =
        """
        WITH bound AS MATERIALIZED (
            SELECT DISTINCT content_source_key, category_set_key
            FROM scfd.content_source_categories
            WHERE content_source_key = ANY($2) AND category_set_key IS NOT NULL)
        SELECT s.id IS NOT NULL AS is_source_stored,
            (SELECT b.category_set_key FROM bound b
             WHERE b.content_source_key = i.content_source_key AND b.category_set_key <> i.category_set_key
             LIMIT 1) AS other_set_key
        FROM unnest($1, $2, $3) WITH ORDINALITY AS i (content_source_id, content_source_key, category_set_key, position)
        LEFT JOIN scfd.content_sources s
            ON s.id = i.content_source_id
            AND s.key = i.content_source_key
        ORDER BY i.position
        """;

    private const string UpsertSql =
        """
        INSERT INTO scfd.content_source_categories AS stored
            (id, content_source_id, content_source_key, external_key, route, category_set_key, created_at, updated_at)
        SELECT i.id, i.content_source_id, i.content_source_key, i.external_key, i.route, i.category_set_key, $7, $7
        FROM unnest($1, $2, $3, $4, $5, $6)
            WITH ORDINALITY AS i (id, content_source_id, content_source_key, external_key, route, category_set_key, position)
        ORDER BY i.position
        ON CONFLICT (content_source_key, external_key) DO UPDATE
        SET route = EXCLUDED.route, category_set_key = COALESCE(EXCLUDED.category_set_key, stored.category_set_key),
            updated_at = EXCLUDED.updated_at
        WHERE stored.content_source_id = EXCLUDED.content_source_id
            AND (stored.route, stored.category_set_key)
                IS DISTINCT FROM (EXCLUDED.route, COALESCE(EXCLUDED.category_set_key, stored.category_set_key))
        RETURNING stored.id, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.content_source_id, s.route) IS NOT DISTINCT FROM (i.content_source_id, i.route)
                AND (i.category_set_key IS NULL OR s.category_set_key IS NOT DISTINCT FROM i.category_set_key) AS is_current
        FROM unnest($1, $2, $3, $4, $5)
            WITH ORDINALITY AS i (content_source_id, content_source_key, external_key, route, category_set_key, position)
        LEFT JOIN scfd.content_source_categories s
            ON s.content_source_key = i.content_source_key
            AND s.external_key = i.external_key
        ORDER BY i.position
        """;

    private readonly Dictionary<Type, ContentSourceKey> _sources = context.Model.FindEntityType(typeof(ContentSourceCategoryEntity))?
        .GetDerivedTypes().ToDictionary(type => type.ClrType, type => (ContentSourceKey)type.GetDiscriminatorValue()!) ?? [];

    /// <inheritdoc />
    protected override bool IsMapped => _sources.Count > 0;

    /// <inheritdoc />
    protected override IQueryable<ContentSourceCategoryEntity> Rows
    {
        get
        {
            ContentSourceKey[] keys = [.. _sources.Values];
            return base.Rows.Where(row => keys.Contains(row.ContentSourceKey));
        }
    }

    /// <inheritdoc />
    protected override FieldError? ValidateRow(ContentSourceCategoryEntity row)
    {
        return _sources.TryGetValue(row.GetType(), out var source) && source == row.ContentSourceKey
            ? null
            : ContentSourceCategoryErrors.UnmappedCategory();
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildConflictCheckCommand(IReadOnlyList<ContentSourceCategoryEntity> rows)
    {
        return BuildCommand(
            ConflictCheckSql,
            BuildColumnParameter(rows, static row => row.ContentSourceId),
            BuildColumnParameter(rows, static row => row.ContentSourceKey.Value),
            BuildColumnParameter(rows, static row => row.CategorySetKey));
    }

    /// <inheritdoc />
    protected override AppError? ValidateConflict(ContentSourceCategoryEntity row, NpgsqlDataReader reader)
    {
        if (!reader.GetBoolean(0))
            return ContentSourceCategoryErrors.SourceNotStored(row.ExternalKey, row.ContentSourceKey.Value);

        return reader.IsDBNull(1)
            ? null
            : ContentSourceCategoryErrors.CategorySetChanged(row.ContentSourceKey.Value, reader.GetString(1), row.CategorySetKey!);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildUpsertCommand(
        IReadOnlyList<ContentSourceCategoryEntity> rows,
        DateTimeOffset now)
    {
        return BuildCommand(
            UpsertSql,
            BuildColumnParameter(rows, static row => row.Id),
            BuildColumnParameter(rows, static row => row.ContentSourceId),
            BuildColumnParameter(rows, static row => row.ContentSourceKey.Value),
            BuildColumnParameter(rows, static row => row.ExternalKey),
            BuildColumnParameter(rows, static row => row.Route),
            BuildColumnParameter(rows, static row => row.CategorySetKey),
            new NpgsqlParameter<DateTimeOffset> { TypedValue = now });
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildReadbackCommand(IReadOnlyList<ContentSourceCategoryEntity> rows)
    {
        return BuildCommand(
            ReadbackSql,
            BuildColumnParameter(rows, static row => row.ContentSourceId),
            BuildColumnParameter(rows, static row => row.ContentSourceKey.Value),
            BuildColumnParameter(rows, static row => row.ExternalKey),
            BuildColumnParameter(rows, static row => row.Route),
            BuildColumnParameter(rows, static row => row.CategorySetKey));
    }
}
