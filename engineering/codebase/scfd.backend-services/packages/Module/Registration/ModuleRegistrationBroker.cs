using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Integrates the registry over the module's store: validates, normalizes and writes its tables.</summary>
/// <remarks>Duplicates are checked before the insert for a readable error; the unique indexes catch the race.</remarks>
internal sealed partial class ModuleRegistrationBroker(
    ScfdDbContext db,
    IUtcClock clock,
    IContentPublisherRepository publishers,
    IContentSourceSettingsRepository settings,
    IServiceProvider services,
    SourceReaders readers,
    IValidator<TenantRegistration> tenantValidator,
    IValidator<ApiKeyIssue> apiKeyValidator,
    IValidator<PipelineDeclaration> declarationValidator,
    IValidator<PipelineUpdate> updateValidator)
    : IRegistrationBroker
{
    /// <summary>Holds PostgreSQL's unique-violation state.</summary>
    private const string UniqueViolation = "23505";

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> GetContentSourceAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        var row = await settings.GetByContentSourceIdAsync(contentSourceId, cancellationToken);

        if (row is null)
            return Result<ContentSourceModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        return Result<ContentSourceModel>.Ok(await ToModelAsync(row, cancellationToken));
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentSourceModel>>> GetAllContentSourcesAsync(CancellationToken cancellationToken = default)
    {
        return Result<IReadOnlyList<ContentSourceModel>>.Ok(await GetAllModelsAsync(cancellationToken));
    }

    /// <summary>Builds a source's model with its catalog entry's on/off state.</summary>
    private async Task<ContentSourceModel> ToModelAsync(ContentSourceSettingsEntity row, CancellationToken cancellationToken)
    {
        var isTurnedOn = row.CatalogKey is not { } key
            || !await db.CatalogRecords.AnyAsync(record => record.Key == key && !record.IsTurnedOn, cancellationToken);
        return row.ToModel(isTurnedOn);
    }

    /// <summary>Builds every source's model in key order, each with its catalog entry's on/off state.</summary>
    private async Task<IReadOnlyList<ContentSourceModel>> GetAllModelsAsync(CancellationToken cancellationToken)
    {
        var rows = await settings.GetAllAsync(cancellationToken);
        var offKeys = await db.CatalogRecords.Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);
        var off = offKeys.ToHashSet(StringComparer.Ordinal);
        return [.. rows
            .OrderBy(row => row.ContentSource!.Key.Value, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CatalogKey is not { } key || !off.Contains(key)))];
    }

    /// <inheritdoc />
    public async Task<Result<IReadOnlyList<ContentPublisherDto>>> GetAllContentPublishersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await publishers.GetAllAsync(cancellationToken);
        return Result<IReadOnlyList<ContentPublisherDto>>.Ok([.. rows
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Id)
            .Select(row => row.ToDto())]);
    }

    /// <summary>Saves the pending rows; a raced unique violation maps to <paramref name="conflict"/>.</summary>
    private async Task<Result<T>> SaveAsync<T>(
        Func<T> model,
        Func<AppError> conflict,
        CancellationToken cancellationToken) where T : notnull
    {
        try
        {
            await NewPipelines.SaveAsync(db, cancellationToken);

            return Result<T>.Ok(model());
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return Result<T>.Fail(conflict());
        }
    }
}
