using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Provides the sync of the declared content sources into the store, by key.</summary>
internal sealed class ContentSourceSyncService(IContentSourceRepository sources, TimeProvider clock) : IContentSourceSyncService
{
    /// <inheritdoc />
    public async Task<Result<ContentSourceSyncOutcome>> SyncAsync(
        IReadOnlyList<ContentSourceSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> publisherIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(publisherIds);

        var now = clock.GetUtcNow();
        List<ContentSourceEntity> inputs = new(specs.Count);
        foreach (var spec in specs)
        {
            // A parent comes only from the publisher range's answer, never from a stored row.
            if (!publisherIds.TryGetValue(spec.ContentPublisherKey, out var publisherId))
                return Result<ContentSourceSyncOutcome>.Fail(ContentPackageSyncErrors.CauseFailed(
                    ContentPackageSyncStageType.Sources,
                    ContentSourceSyncErrors.PublisherNotStored(spec.Key.Value, spec.ContentPublisherKey.Value),
                    spec.Key,
                    spec.ContentPublisherKey));

            inputs.Add(new ContentSourceEntity
            {
                Id = Guid.CreateVersion7(now),
                Key = spec.Key,
                ContentPublisherId = publisherId,
                ContentPublisherKey = spec.ContentPublisherKey,
                Name = spec.Name,
                PlatformInstanceType = spec.PlatformInstanceType,
                Url = spec.Url,
                ReadMethod = spec.ReadMethod,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if ((await ContentRangeOutcomes.UpsertRangeAsync(sources, inputs, ContentPackageSyncStageType.Sources,
                static source => (source.Key, source.ContentPublisherKey), cancellationToken)).IsFailure(out var error, out var range))
            return Result<ContentSourceSyncOutcome>.Fail(error);

        return Result<ContentSourceSyncOutcome>.Ok(new()
        {
            // A later vector refers to a source by its stored id, so the accepted copy holds it.
            Accepted = inputs.Zip(range.StoredIds, (input, storedId) => input with { Id = storedId }).ToDictionary(source => source.Key),
            InsertedIds = range.InsertedIds,
            Added = range.InsertedIds.Count,
            Updated = range.Updated,
        });
    }
}
