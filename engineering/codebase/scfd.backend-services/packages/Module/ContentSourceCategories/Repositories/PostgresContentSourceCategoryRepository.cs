using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;

using MemberKey = (ContentSourceKey ContentSourceKey, string ExternalKey);
using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Accesses content source categories in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the category root and each source's closed type.</param>
/// <param name="validator">The category's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted categories.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentSourceCategoryRepository(
    ScfdDbContext context,
    IValidator<ContentSourceCategoryEntity> validator,
    TimeProvider clock,
    ILogger<PostgresContentSourceCategoryRepository> logger)
    : PostgresContentUpsertRepository<ContentSourceCategoryEntity, MemberKey>(context, validator, clock, logger),
        IContentSourceCategoryRepository
{
    /// <summary>Holds the deferred unique constraint on a source's final routes.</summary>
    private const string RouteConstraint = "ux_content_source_categories_source_route";

    // Routes may move between members of one range, so only the commit decides whether they are unique.
    private const string PreflightSql =
        """
        SELECT s.id IS NOT NULL AS is_source_stored
        FROM unnest($1, $2) WITH ORDINALITY AS i (content_source_id, content_source_key, position)
        LEFT JOIN scfd.content_sources s
            ON s.id = i.content_source_id
            AND s.key = i.content_source_key
        ORDER BY i.position
        """;

    private const string UpsertSql =
        """
        INSERT INTO scfd.content_source_categories AS stored
            (id, content_source_id, content_source_key, external_key, route, created_at, updated_at)
        SELECT i.id, i.content_source_id, i.content_source_key, i.external_key, i.route, $6, $6
        FROM unnest($1, $2, $3, $4, $5)
            WITH ORDINALITY AS i (id, content_source_id, content_source_key, external_key, route, position)
        ORDER BY i.position
        ON CONFLICT (content_source_key, external_key) DO UPDATE
        SET route = EXCLUDED.route, updated_at = EXCLUDED.updated_at
        WHERE stored.content_source_id = EXCLUDED.content_source_id
            AND stored.route IS DISTINCT FROM EXCLUDED.route
        RETURNING stored.content_source_key, stored.external_key, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.content_source_id, s.route) IS NOT DISTINCT FROM (i.content_source_id, i.route) AS is_current
        FROM unnest($1, $2, $3, $4)
            WITH ORDINALITY AS i (content_source_id, content_source_key, external_key, route, position)
        LEFT JOIN scfd.content_source_categories s
            ON s.content_source_key = i.content_source_key
            AND s.external_key = i.external_key
        ORDER BY i.position
        """;

    private readonly Dictionary<Type, ContentSourceKey> sources = context.Model.FindEntityType(typeof(ContentSourceCategoryEntity))?
        .GetDerivedTypes().ToDictionary(type => type.ClrType, type => (ContentSourceKey)type.GetDiscriminatorValue()!) ?? [];

    /// <inheritdoc />
    protected override string TableName => ContentSourceCategoryEntityConfiguration.TableName;

    protected override bool IsMapped => sources.Count > 0;

    protected override IQueryable<ContentSourceCategoryEntity> Rows
    {
        get
        {
            ContentSourceKey[] keys = [.. sources.Values];
            return base.Rows.Where(row => keys.Contains(row.ContentSourceKey));
        }
    }

    protected override bool Maps(ContentSourceCategoryEntity row) =>
        sources.TryGetValue(row.GetType(), out var source) && source == row.ContentSourceKey;

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentSourceCategoryEntity>> GetBySourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default) =>
        IsMapped
            ? await Rows.Where(row => row.ContentSourceId == contentSourceId)
                .OrderBy(row => row.CreatedAt).ThenBy(row => row.Id).ToListAsync(cancellationToken)
            : [];

    /// <inheritdoc />
    public Task<Result> UpdateRangeAsync(IEnumerable<ContentSourceCategoryEntity> categories, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return ApplyAsync(categories as IReadOnlyList<ContentSourceCategoryEntity> ?? [.. categories], cancellationToken);
    }

    protected override string? ChangedIdentity(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity candidate)
    {
        if (stored.ContentSourceId != candidate.ContentSourceId)
            return nameof(candidate.ContentSourceId);
        if (stored.ContentSourceKey != candidate.ContentSourceKey)
            return nameof(candidate.ContentSourceKey);
        return stored.HasSameMember(candidate) ? null : "External";
    }

    protected override void ApplyChanges(ContentSourceCategoryEntity stored, ContentSourceCategoryEntity candidate)
    {
        stored.Route = candidate.Route;
        stored.UpdatedAt = candidate.UpdatedAt;
    }

    /// <inheritdoc />
    protected override RangeValidation ValidateRange(
        IReadOnlyList<ContentSourceCategoryEntity> entities,
        IValidator<ContentSourceCategoryEntity> validator,
        UpsertRangeOptions options,
        CancellationToken cancellationToken)
    {
        return ContentUpsertRangeValidator.Validate(entities, validator, Maps, options, cancellationToken);
    }

    /// <inheritdoc />
    protected override MemberKey KeyOf(ContentSourceCategoryEntity row) => (row.ContentSourceKey, row.ExternalKey);

    /// <inheritdoc />
    protected override MemberKey ReadKey(NpgsqlDataReader reader)
    {
        return (new ContentSourceKey(reader.GetString(0)), reader.GetString(1));
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand PreflightCommand(IReadOnlyList<ContentSourceCategoryEntity> rows)
    {
        return Command(
            PreflightSql,
            Column(rows, static row => row.ContentSourceId),
            Column(rows, static row => row.ContentSourceKey.Value));
    }

    /// <inheritdoc />
    protected override AppError? PreflightError(ContentSourceCategoryEntity row, NpgsqlDataReader reader)
    {
        return reader.GetBoolean(0)
            ? null
            : ContentSourceCategoryErrors.SourceNotStored(row.ExternalKey, row.ContentSourceKey.Value);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand UpsertCommand(
        IReadOnlyList<ContentSourceCategoryEntity> rows,
        DateTimeOffset now)
    {
        return Command(
            UpsertSql,
            Column(rows, static row => row.Id),
            Column(rows, static row => row.ContentSourceId),
            Column(rows, static row => row.ContentSourceKey.Value),
            Column(rows, static row => row.ExternalKey),
            Column(rows, static row => row.Route),
            new NpgsqlParameter<DateTimeOffset> { TypedValue = now });
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand ReadbackCommand(IReadOnlyList<ContentSourceCategoryEntity> rows)
    {
        return Command(
            ReadbackSql,
            Column(rows, static row => row.ContentSourceId),
            Column(rows, static row => row.ContentSourceKey.Value),
            Column(rows, static row => row.ExternalKey),
            Column(rows, static row => row.Route));
    }

    /// <inheritdoc />
    protected override AppError? ConstraintError(PostgresException exception)
    {
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, RouteConstraint) =>
                ContentSourceCategoryErrors.RangeRouteTaken(),
            (PostgresErrorCodes.ForeignKeyViolation, ContentSourceCategoryEntityConfiguration.ContentSourceConstraint)
                => ContentSourceCategoryErrors.RangeSourceNotStored(),
            _ => null,
        };
    }
}
