using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Catalog;

/// <summary>Lists the instance's source catalog and turns its entries on and off.</summary>
/// <remarks>The list merges every registered <see cref="IContentSourceCatalog"/> with the instance's records.</remarks>
/// <param name="catalogs">The catalogs the host registered.</param>
/// <param name="repository">The instance's records.</param>
public sealed class ContentSourceCatalogBroker(IEnumerable<IContentSourceCatalog> catalogs, PostgresContentSourceCatalogRepository repository)
{
    /// <summary>Gets every registered entry with its state, record and the sources it set up.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    public async Task<IReadOnlyList<CatalogContentSourceModel>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entries = catalogs.SelectMany(catalog => catalog.Entries()).ToList();

        if (entries.Count == 0)
            return [];

        var records = await repository.GetAllRecordsAsync(cancellationToken);
        var stamped = await repository.GetStampedContentSourcesAsync(cancellationToken);

        return [.. entries.Select(entry => Model(entry, records, stamped))];
    }

    /// <summary>Turns an entry on or off.</summary>
    /// <remarks>Turning on a <c>new</c> entry sets it up first; a failed set-up is a <c>Conflict</c>.</remarks>
    /// <param name="key">The entry's key.</param>
    /// <param name="isTurnedOn">Whether the entry is turned on.</param>
    /// <param name="updatedBy">The caller's subject, or <c>operator-key</c>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The entry now; <c>NotFound</c> for an unknown key, <c>Conflict</c> for a failed set-up.</returns>
    public async Task<Result<CatalogContentSourceModel>> SwitchAsync(
        string key,
        bool isTurnedOn,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(updatedBy);

        IContentSourceCatalog? owner = catalogs.FirstOrDefault(catalog => catalog.Entries().Any(entry => entry.Key == key));

        if (owner is null)
            return Result<CatalogContentSourceModel>.Fail(ContentSourceCatalogErrorTexts.EntryNotFound.ToError(AppErrorType.NotFound, [("key", key)]));

        var current = (await GetAllAsync(cancellationToken)).Single(model => model.Key == key);

        if (isTurnedOn && current.Status == CatalogStatus.On)
            return Result<CatalogContentSourceModel>.Ok(current);

        if (isTurnedOn && current.ContentSources.Count == 0)
        {
            var setUp = await owner.SetUpAsync(key, cancellationToken);

            if (setUp is not Result<CatalogSetUp>.Success { Value: var value })
                return Result<CatalogContentSourceModel>.Fail(((Result<CatalogSetUp>.Failure)setUp).Error with { Type = AppErrorType.Conflict });

            await repository.StampRangeAsync(key, value.ContentSourceIds, cancellationToken);
        }
        await repository.SetAsync(key, isTurnedOn, updatedBy, cancellationToken);

        return Result<CatalogContentSourceModel>.Ok((await GetAllAsync(cancellationToken)).Single(model => model.Key == key));
    }

    private static CatalogContentSourceModel Model(
        CatalogEntry entry,
        IReadOnlyDictionary<string, CatalogRecord> records,
        IReadOnlyDictionary<string, IReadOnlyList<CatalogContentSourceRef>> stamped)
    {
        records.TryGetValue(entry.Key, out var record);
        IReadOnlyList<CatalogContentSourceRef> sources = stamped.GetValueOrDefault(entry.Key) ?? [];
        return new CatalogContentSourceModel
        {
            Key = entry.Key, Catalog = entry.Catalog, Name = entry.Name, Description = entry.Description, Type = entry.Type,
            Hosts = entry.Hosts, Channels = entry.Channels,
            Status = record is null ? sources.Count > 0 ? CatalogStatus.On : CatalogStatus.New : record.IsTurnedOn ? CatalogStatus.On : CatalogStatus.Off,
            UpdatedAtUtc = record?.UpdatedAtUtc, UpdatedBy = record?.UpdatedBy, ContentSources = sources,
        };
    }
}
