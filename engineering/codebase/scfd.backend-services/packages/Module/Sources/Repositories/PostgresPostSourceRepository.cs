using Microsoft.EntityFrameworkCore;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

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
        db.PostSources.AsNoTracking().SingleOrDefaultAsync(source => source.Key == key, cancellationToken);

    /// <summary>Determines whether a source holds the key.</summary>
    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken) =>
        db.PostSources.AnyAsync(source => source.Key == key, cancellationToken);

    /// <summary>Determines whether a source of the type already reads the address.</summary>
    public Task<bool> IsAddressTakenAsync(PostSourceType type, string url, CancellationToken cancellationToken) =>
        db.PostSources.AnyAsync(source => source.Type == type && source.Url == url, cancellationToken);

    /// <summary>Adds the source to the current unit of work.</summary>
    public void Add(PostSourceEntity source) => db.PostSources.Add(source);

    /// <summary>Gets the source's registered configuration and catalog state.</summary>
    public async Task<PostSourceModel> GetModelAsync(PostSourceEntity source, CancellationToken cancellationToken)
    {
        var checkPolicy = source.CheckPolicyId is { } id
            ? await db.CheckPolicies.AsNoTracking().Where(policy => policy.Id == id).Select(policy => policy.Key).SingleOrDefaultAsync(cancellationToken)
            : null;
        var isTurnedOn = source.CatalogKey is not { } key
            || !await db.CatalogRecords.AnyAsync(record => record.Key == key && !record.IsTurnedOn, cancellationToken);

        return source.ToModel(checkPolicy, isTurnedOn);
    }

    /// <summary>Gets all sources in key order.</summary>
    public async Task<IReadOnlyList<PostSourceModel>> GetAllAsync(CancellationToken cancellationToken)
    {
        var keys = await db.CheckPolicies.AsNoTracking().ToDictionaryAsync(policy => policy.Id, policy => policy.Key, cancellationToken);
        var rows = await db.PostSources.AsNoTracking().ToListAsync(cancellationToken);
        var offKeys = await db.CatalogRecords.Where(record => !record.IsTurnedOn).Select(record => record.Key).ToListAsync(cancellationToken);
        var off = offKeys.ToHashSet(StringComparer.Ordinal);

        return [.. rows
            .OrderBy(row => row.Key, StringComparer.Ordinal)
            .Select(row => row.ToModel(row.CheckPolicyId is { } id ? keys.GetValueOrDefault(id) : null,
                row.CatalogKey is not { } key || !off.Contains(key)))];
    }
}
