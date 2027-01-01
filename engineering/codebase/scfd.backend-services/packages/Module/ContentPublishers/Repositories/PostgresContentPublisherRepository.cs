using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Postgres.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses content publishers in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the publishers.</param>
/// <param name="validator">The publisher's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted publishers.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentPublisherRepository(
    ScfdDbContext context,
    IValidator<ContentPublisherEntity> validator,
    IUtcClock clock,
    ILogger<PostgresContentPublisherRepository> logger)
    : PostgresUpsertRangeRepository<ContentPublisherEntity, OrganizationKey>(
            context,
            validator,
            static exception => exception.ToContentPublisherError(),
            clock,
            logger),
        IContentPublisherRepository
{
    private const string ConflictCheckSql =
        """
        SELECT
            p.key AS holder_key,
            count(*) OVER (PARTITION BY lower(i.name)) > 1 AS is_repeated
        FROM unnest($1, $2) WITH ORDINALITY AS i (key, name, position)
        LEFT JOIN scfd.content_publishers p
            ON lower(p.name) = lower(i.name)
            AND p.key <> i.key
        ORDER BY i.position
        """;

    private const string UpsertSql =
        """
        INSERT INTO scfd.content_publishers AS stored
            (id, key, name, description, logo_file_id, created_at, updated_at)
        SELECT i.id, i.key, i.name, i.description, i.logo_file_id, $6, $6
        FROM unnest($1, $2, $3, $4, $5)
            WITH ORDINALITY AS i (id, key, name, description, logo_file_id, position)
        ORDER BY i.position
        ON CONFLICT (key) DO UPDATE
        SET name = EXCLUDED.name, description = EXCLUDED.description, logo_file_id = EXCLUDED.logo_file_id,
            updated_at = EXCLUDED.updated_at
        WHERE (stored.name, stored.description, stored.logo_file_id)
            IS DISTINCT FROM (EXCLUDED.name, EXCLUDED.description, EXCLUDED.logo_file_id)
        RETURNING stored.id, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.name, s.description, s.logo_file_id)
                IS NOT DISTINCT FROM (i.name, i.description, i.logo_file_id) AS is_current
        FROM unnest($1, $2, $3, $4)
            WITH ORDINALITY AS i (key, name, description, logo_file_id, position)
        LEFT JOIN scfd.content_publishers s ON s.key = i.key
        ORDER BY i.position
        """;

    /// <inheritdoc />
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default)
    {
        return Rows.SingleOrDefaultAsync(row => row.Key == key, cancellationToken);
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildConflictCheckCommand(IReadOnlyList<ContentPublisherEntity> rows)
    {
        return BuildCommand(
            ConflictCheckSql,
            BuildColumnParameter(rows, static row => row.Key.Value),
            BuildColumnParameter(rows, static row => row.Name));
    }

    /// <inheritdoc />
    protected override AppError? ValidateConflict(ContentPublisherEntity row, NpgsqlDataReader reader)
    {
        if (!reader.IsDBNull(0))
            return RegistrationErrors.ContentPublisherNameTaken(row.Name, reader.GetString(0), row.Key.Value);

        return reader.GetBoolean(1) ? ContentPublisherErrors.NameRepeated(row.Key.Value, row.Name) : null;
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildUpsertCommand(
        IReadOnlyList<ContentPublisherEntity> rows,
        DateTimeOffset now)
    {
        return BuildCommand(
            UpsertSql,
            BuildColumnParameter(rows, static row => row.Id),
            BuildColumnParameter(rows, static row => row.Key.Value),
            BuildColumnParameter(rows, static row => row.Name),
            BuildColumnParameter(rows, static row => row.Description),
            BuildColumnParameter(rows, static row => row.LogoFileId),
            new NpgsqlParameter<DateTimeOffset> { TypedValue = now });
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand BuildReadbackCommand(IReadOnlyList<ContentPublisherEntity> rows)
    {
        return BuildCommand(
            ReadbackSql,
            BuildColumnParameter(rows, static row => row.Key.Value),
            BuildColumnParameter(rows, static row => row.Name),
            BuildColumnParameter(rows, static row => row.Description),
            BuildColumnParameter(rows, static row => row.LogoFileId));
    }
}
