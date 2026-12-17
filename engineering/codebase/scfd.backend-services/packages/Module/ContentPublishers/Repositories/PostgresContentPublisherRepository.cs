using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Validators;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Accesses content publishers in the SCFD store.</summary>
/// <param name="context">The SCFD context, which maps the publishers.</param>
/// <param name="validator">The publisher's validator, which guards every write.</param>
/// <param name="clock">The clock that stamps upserted publishers.</param>
/// <param name="logger">The repository's logger.</param>
internal sealed class PostgresContentPublisherRepository(
    ScfdDbContext context,
    IValidator<ContentPublisherEntity> validator,
    TimeProvider clock,
    ILogger<PostgresContentPublisherRepository> logger)
    : PostgresContentUpsertRepository<ContentPublisherEntity, OrganizationKey>(context, validator, clock, logger),
        IContentPublisherRepository
{
    /// <summary>Holds the unique index on the publisher's name in lower case.</summary>
    private const string NameIndex = "ux_content_publishers_name";

    private const string PreflightSql =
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
            (id, key, name, description, logo_file_id, is_registered, created_at, updated_at)
        SELECT i.id, i.key, i.name, i.description, i.logo_file_id, i.is_registered, $7, $7
        FROM unnest($1, $2, $3, $4, $5, $6)
            WITH ORDINALITY AS i (id, key, name, description, logo_file_id, is_registered, position)
        ORDER BY i.position
        ON CONFLICT (key) DO UPDATE
        SET name = EXCLUDED.name, description = EXCLUDED.description, logo_file_id = EXCLUDED.logo_file_id,
            is_registered = EXCLUDED.is_registered, updated_at = EXCLUDED.updated_at
        WHERE (stored.name, stored.description, stored.logo_file_id, stored.is_registered)
            IS DISTINCT FROM (EXCLUDED.name, EXCLUDED.description, EXCLUDED.logo_file_id, EXCLUDED.is_registered)
        RETURNING stored.key, OLD.id IS NULL AS is_inserted
        """;

    private const string ReadbackSql =
        """
        SELECT i.position - 1 AS sent_index, s.id,
            (s.name, s.description, s.logo_file_id, s.is_registered)
                IS NOT DISTINCT FROM (i.name, i.description, i.logo_file_id, i.is_registered) AS is_current
        FROM unnest($1, $2, $3, $4, $5)
            WITH ORDINALITY AS i (key, name, description, logo_file_id, is_registered, position)
        LEFT JOIN scfd.content_publishers s ON s.key = i.key
        ORDER BY i.position
        """;

    /// <inheritdoc />
    protected override string TableName => ContentPublisherEntityConfiguration.TableName;

    /// <inheritdoc />
    public Task<ContentPublisherEntity?> GetByKeyAsync(OrganizationKey key, CancellationToken cancellationToken = default) =>
        Rows.SingleOrDefaultAsync(row => row.Key == key, cancellationToken);

    /// <inheritdoc />
    public Task<Result> UpdateAsync(ContentPublisherEntity entity, CancellationToken cancellationToken = default) =>
        ApplyAsync([entity], cancellationToken);

    protected override string? ChangedIdentity(ContentPublisherEntity stored, ContentPublisherEntity candidate) =>
        stored.Key != candidate.Key ? nameof(candidate.Key) : null;

    protected override void ApplyChanges(ContentPublisherEntity stored, ContentPublisherEntity candidate)
    {
        stored.Name = candidate.Name;
        stored.Description = candidate.Description;
        stored.LogoFileId = candidate.LogoFileId;
        stored.IsRegistered = candidate.IsRegistered;
        stored.UpdatedAt = candidate.UpdatedAt;
    }

    /// <inheritdoc />
    protected override RangeValidation ValidateRange(
        IReadOnlyList<ContentPublisherEntity> entities,
        IValidator<ContentPublisherEntity> validator,
        UpsertRangeOptions options,
        CancellationToken cancellationToken)
    {
        return ContentUpsertRangeValidator.Validate(entities, validator, options, cancellationToken);
    }

    /// <inheritdoc />
    protected override OrganizationKey KeyOf(ContentPublisherEntity row) => row.Key;

    /// <inheritdoc />
    protected override OrganizationKey ReadKey(NpgsqlDataReader reader)
    {
        return new OrganizationKey(reader.GetString(0));
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand PreflightCommand(IReadOnlyList<ContentPublisherEntity> rows)
    {
        return Command(
            PreflightSql,
            Column(rows, static row => row.Key.Value),
            Column(rows, static row => row.Name));
    }

    /// <inheritdoc />
    protected override AppError? PreflightError(ContentPublisherEntity row, NpgsqlDataReader reader)
    {
        if (!reader.IsDBNull(0))
            return RegistrationErrors.ContentPublisherNameTaken(row.Name, reader.GetString(0), row.Key.Value);

        return reader.GetBoolean(1) ? ContentPublisherErrors.NameRepeated(row.Key.Value, row.Name) : null;
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand UpsertCommand(
        IReadOnlyList<ContentPublisherEntity> rows,
        DateTimeOffset now)
    {
        return Command(
            UpsertSql,
            Column(rows, static row => row.Id),
            Column(rows, static row => row.Key.Value),
            Column(rows, static row => row.Name),
            Column(rows, static row => row.Description),
            Column(rows, static row => row.LogoFileId),
            Column(rows, static row => row.IsRegistered),
            new NpgsqlParameter<DateTimeOffset> { TypedValue = now });
    }

    /// <inheritdoc />
    protected override NpgsqlBatchCommand ReadbackCommand(IReadOnlyList<ContentPublisherEntity> rows)
    {
        return Command(
            ReadbackSql,
            Column(rows, static row => row.Key.Value),
            Column(rows, static row => row.Name),
            Column(rows, static row => row.Description),
            Column(rows, static row => row.LogoFileId),
            Column(rows, static row => row.IsRegistered));
    }

    /// <inheritdoc />
    protected override AppError? ConstraintError(PostgresException exception)
    {
        return (exception.SqlState, exception.ConstraintName) switch
        {
            (PostgresErrorCodes.UniqueViolation, NameIndex) => ContentPublisherErrors.RangeNameTaken(),
            _ => null,
        };
    }
}
