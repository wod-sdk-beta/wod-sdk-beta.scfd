using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses registered content sources.</summary>
internal sealed class PostgresContentSourceRepository(ScfdDbContext db)
{
    /// <summary>Gets the source by identifier.</summary>
    public Task<ContentSourceSettingsEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.ContentSourceSettings.AsNoTracking().SingleOrDefaultAsync(source => source.ContentSourceId == id, cancellationToken);

    /// <summary>Gets the source under a row lock in the current transaction.</summary>
    public async Task<ContentSourceSettingsEntity?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        var source = await RelationalQueryableExtensions.FromSql(db.ContentSourceSettings, $"""
            SELECT * FROM scfd.content_source_settings WHERE content_source_id = {id} FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken);

        if (source is not null)
            await db.Entry(source).ReloadAsync(cancellationToken);

        return source;
    }

    /// <summary>Gets the source by its key.</summary>
    public Task<ContentSourceSettingsEntity?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.ContentSourceSettings.AsNoTracking().SingleOrDefaultAsync(source => source.ContentSource!.Key == new ContentSourceKey(key), cancellationToken);

    /// <summary>Gets the source by its key, locked for the transaction's update.</summary>
    public async Task<ContentSourceSettingsEntity?> GetByKeyForUpdateAsync(string key, CancellationToken cancellationToken)
    {
        var id = await db.ContentSourceSettings.AsNoTracking().Where(source => source.ContentSource!.Key == new ContentSourceKey(key)).Select(source => (Guid?)source.ContentSourceId).SingleOrDefaultAsync(cancellationToken);

        return id is { } found ? await GetByIdForUpdateAsync(found, cancellationToken) : null;
    }

    /// <summary>Determines whether a source holds the key.</summary>
    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) =>
        db.ContentSources.AnyAsync(source => source.Key == new ContentSourceKey(key), cancellationToken);

    /// <summary>Determines whether a source of the platform already reads the address.</summary>
    public Task<bool> IsAddressTakenAsync(PlatformInstanceType platformInstanceType, string url, CancellationToken cancellationToken) =>
        db.ContentSources.AnyAsync(source => source.PlatformInstanceType == platformInstanceType && source.Url == new Uri(url, UriKind.Absolute), cancellationToken);

    /// <summary>Adds the source to the current unit of work.</summary>
    public void Add(ContentSourceSettingsEntity source) => db.ContentSourceSettings.Add(source);

    /// <summary>Gets the source's registered configuration and catalog state.</summary>
    public async Task<ContentSourceModel> GetModelAsync(ContentSourceSettingsEntity source, CancellationToken cancellationToken)
    {
        var isTurnedOn = source.CatalogKey is not { } key
            || !await db.CatalogRecords.AnyAsync(record => record.Key == key && !record.IsTurnedOn, cancellationToken);

        return source.ToModel(isTurnedOn);
    }

    /// <summary>Gets all sources in key order.</summary>
    public async Task<IReadOnlyList<ContentSourceModel>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rows = await db.ContentSourceSettings.AsNoTracking().ToListAsync(cancellationToken);
        var offKeys = await db.CatalogRecords.Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);
        var off = offKeys.ToHashSet(StringComparer.Ordinal);

        return [.. rows
            .OrderBy(row => row.ContentSource!.Key.Value, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CatalogKey is not { } key || !off.Contains(key)))];
    }
}
