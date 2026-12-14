using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses registered post sources.</summary>
internal sealed class PostgresPostSourceRepository(ScfdDbContext db)
{
    /// <summary>Gets the source by identifier.</summary>
    public Task<PostSourceEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.PostSources.AsNoTracking().SingleOrDefaultAsync(source => source.Id == id, cancellationToken);

    /// <summary>Gets the source under a row lock in the current transaction.</summary>
    public async Task<PostSourceEntity?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken)
    {
        var source = await RelationalQueryableExtensions.FromSql(db.PostSources, $"""
            SELECT * FROM scfd.post_sources WHERE id = {id} FOR UPDATE
            """).SingleOrDefaultAsync(cancellationToken);

        if (source is not null)
            await db.Entry(source).ReloadAsync(cancellationToken);

        return source;
    }

    /// <summary>Gets the source by its key.</summary>
    public Task<PostSourceEntity?> GetByKeyAsync(string key, CancellationToken cancellationToken) =>
        db.PostSources.AsNoTracking().SingleOrDefaultAsync(source => source.ContentSource!.Key == new ContentSourceKey(key), cancellationToken);

    /// <summary>Gets the source by its key, locked for the transaction's update.</summary>
    public async Task<PostSourceEntity?> GetByKeyForUpdateAsync(string key, CancellationToken cancellationToken)
    {
        var id = await db.PostSources.AsNoTracking().Where(source => source.ContentSource!.Key == new ContentSourceKey(key)).Select(source => (Guid?)source.Id).SingleOrDefaultAsync(cancellationToken);

        return id is { } found ? await GetByIdForUpdateAsync(found, cancellationToken) : null;
    }

    /// <summary>Determines whether a source holds the key.</summary>
    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) =>
        db.ContentSources.AnyAsync(source => source.Key == new ContentSourceKey(key), cancellationToken);

    /// <summary>Determines whether a source of the platform already reads the address.</summary>
    public Task<bool> IsAddressTakenAsync(PlatformInstanceType platformInstanceType, string url, CancellationToken cancellationToken) =>
        db.ContentSources.AnyAsync(source => source.PlatformInstanceType == platformInstanceType && source.Url == new Uri(url, UriKind.Absolute), cancellationToken);

    /// <summary>Adds the source to the current unit of work.</summary>
    public void Add(PostSourceEntity source) => db.PostSources.Add(source);

    /// <summary>Gets the source's registered configuration and catalog state.</summary>
    public async Task<PostSourceModel> GetModelAsync(PostSourceEntity source, CancellationToken cancellationToken)
    {
        var isTurnedOn = source.CatalogKey is not { } key
            || !await db.CatalogRecords.AnyAsync(record => record.Key == key && !record.IsTurnedOn, cancellationToken);

        return source.ToModel(isTurnedOn);
    }

    /// <summary>Gets all sources in key order.</summary>
    public async Task<IReadOnlyList<PostSourceModel>> GetAllAsync(CancellationToken cancellationToken)
    {
        var rows = await db.PostSources.AsNoTracking().ToListAsync(cancellationToken);
        var offKeys = await db.CatalogRecords.Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);
        var off = offKeys.ToHashSet(StringComparer.Ordinal);

        return [.. rows
            .OrderBy(row => row.ContentSource!.Key.Value, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CatalogKey is not { } key || !off.Contains(key)))];
    }
}
