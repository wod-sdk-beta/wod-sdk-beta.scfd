using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Errors;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Services;

/// <summary>Provides the sync of the declared content sources into the store, by key.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Registration/README.md</c>.</remarks>
public sealed class ContentSourceSyncService(IEnumerable<ContentPackageDeclaration> declarations,
    IContentSourceRepository sources, IContentPublisherRepository publishers, TimeProvider clock) : IContentSourceSyncService
{
    private readonly ContentSourceSpec[] declared = [.. declarations.SelectMany(declaration => declaration.ContentSources).DistinctBy(spec => spec.Key)];

    /// <inheritdoc />
    public async Task<ContentSourceSyncPlan> PlanAsync(CancellationToken cancellationToken = default)
    {
        var stored = await sources.GetAllAsync(cancellationToken);
        var byKey = stored.ToDictionary(source => source.Key);
        var publisherIds = (await publishers.GetAllAsync(cancellationToken)).ToDictionary(publisher => publisher.Key, publisher => publisher.Id);
        var now = clock.GetUtcNow();
        List<ContentSourceEntity> added = [], updated = [], restored = [];
        List<ContentSourceSyncConflict> conflicts = [];
        foreach (var spec in declared)
        {
            if (!publisherIds.TryGetValue(spec.ContentPublisherKey, out var publisherId))
            {
                conflicts.Add(new() { Key = spec.Key, Error = ContentSourceSyncErrors.PublisherNotStored(spec.Key.Value, spec.ContentPublisherKey.Value) });
                continue;
            }

            if (!byKey.TryGetValue(spec.Key, out var row))
            {
                added.Add(new ContentSourceEntity
                {
                    Id = Guid.CreateVersion7(now), Key = spec.Key, ContentPublisherId = publisherId, ContentPublisherKey = spec.ContentPublisherKey,
                    Name = spec.Name, PlatformInstanceType = spec.PlatformInstanceType, Url = spec.Url, ReadMethod = spec.ReadMethod,
                    IsRegistered = true, CreatedAt = now, UpdatedAt = now,
                });
                continue;
            }

            string[] changed = [.. ImmutableChanges(row, spec, publisherId)];
            if (changed.Length > 0)
            {
                conflicts.Add(new() { Key = spec.Key, Error = ContentSourceSyncErrors.ImmutableFieldsChanged(spec.Key.Value, changed) });
                continue;
            }

            var next = row with { Name = spec.Name, ReadMethod = spec.ReadMethod, IsRegistered = true };
            if (next != row)
                (row.IsRegistered ? updated : restored).Add(next with { UpdatedAt = now });
        }

        var keys = declared.Select(spec => spec.Key).ToHashSet();
        return new ContentSourceSyncPlan
        {
            Added = added,
            Updated = updated,
            Retired = [.. stored.Where(row => row.IsRegistered && !keys.Contains(row.Key)).Select(row => row with { IsRegistered = false, UpdatedAt = now })],
            Restored = restored,
            Conflicts = conflicts,
        };
    }

    /// <inheritdoc />
    public async Task<Result> ApplyAsync(ContentSourceSyncPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Added.Count > 0 && await sources.CreateRangeAsync(plan.Added, cancellationToken) is Result.Failure failed)
            return failed;
        foreach (var row in plan.Updated.Concat(plan.Retired).Concat(plan.Restored))
        {
            if (await sources.UpdateAsync(row, cancellationToken) is Result.Failure failure)
                return failure;
        }

        return Result.Ok();
    }

    private static IEnumerable<string> ImmutableChanges(ContentSourceEntity row, ContentSourceSpec spec, Guid publisherId)
    {
        if (row.ContentPublisherId != publisherId || row.ContentPublisherKey != spec.ContentPublisherKey)
            yield return nameof(ContentSourceSpec.ContentPublisherKey);
        if (row.PlatformInstanceType != spec.PlatformInstanceType)
            yield return nameof(ContentSourceSpec.PlatformInstanceType);
        if (row.Url != spec.Url)
            yield return nameof(ContentSourceSpec.Url);
    }
}
