using System.Collections.Frozen;
using WoD.Sdk.Beta.Be.Data.Abstractions;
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

using RangeRead = Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Provides the sync of the declared content sources into the store, by key.</summary>
internal sealed class ContentSourceSyncService(IContentSourceRepository sources, TimeProvider clock) : IContentSourceSyncService
{
    /// <inheritdoc />
    public async Task<Result<ContentSourceSyncPlan>> PlanAsync(
        IReadOnlyList<ContentSourceSpec> specs,
        IReadOnlyDictionary<OrganizationKey, Guid> publisherIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specs);
        ArgumentNullException.ThrowIfNull(publisherIds);

        var now = clock.GetUtcNow();
        List<ContentSourceEntity> inputs = [];
        foreach (var spec in specs)
        {
            // A parent comes only from the publisher range's answer, never from a stored row.
            if (!publisherIds.TryGetValue(spec.ContentPublisherKey, out var publisherId))
                return Result<ContentSourceSyncPlan>.Fail(ContentPackageSyncErrors.CauseFailed(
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
                IsRegistered = true,
                CreatedAt = now,
                UpdatedAt = now,
            });
        }

        if (inputs.Count == 0)
            return Result<ContentSourceSyncPlan>.Ok(new ContentSourceSyncPlan());

        var declared = inputs.Select(input => input.Key).ToFrozenSet();

        return Result<ContentSourceSyncPlan>.Ok(new ContentSourceSyncPlan
        {
            Inputs = inputs,
            UnregisteredKeys = (await sources.GetAllAsync(cancellationToken))
                .Where(row => !row.IsRegistered && declared.Contains(row.Key))
                .Select(row => row.Key)
                .ToFrozenSet(),
        });
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceSyncOutcome>> ApplyAsync(ContentSourceSyncPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Inputs.Count == 0)
            return Result<ContentSourceSyncOutcome>.Ok(new() { Accepted = FrozenDictionary<ContentSourceKey, ContentSourceEntity>.Empty });

        var read = ContentRangeOutcomes.Read(
            await sources.UpsertRangeAsync(plan.Inputs, UpsertRangeOptions.Default, cancellationToken), plan.Inputs.Count);
        if (read is RangeRead.Failure { Error: var failures })
        {
            var failed = ContentRangeOutcomes.FirstFailed(failures, plan.Inputs);
            return Result<ContentSourceSyncOutcome>.Fail(ContentPackageSyncErrors.RangeFailed(
                ContentPackageSyncStageType.Sources, failures, failed?.Key, failed?.ContentPublisherKey));
        }

        var outcomes = ((RangeRead.Success)read).Value;
        int added = 0, updated = 0, restored = 0;
        Dictionary<ContentSourceKey, ContentSourceEntity> accepted = [];
        List<Guid> insertedIds = [];
        for (var index = 0; index < outcomes.Count; index++)
        {
            var input = plan.Inputs[index];
            var storedId = outcomes[index].StoredValue;
            accepted[input.Key] = input with { Id = storedId };
            switch (outcomes[index].ActionType)
            {
                case UpsertActionType.Inserted:
                    added++;
                    insertedIds.Add(storedId);
                    break;
                case UpsertActionType.Updated when plan.UnregisteredKeys.Contains(input.Key):
                    restored++;
                    break;
                case UpsertActionType.Updated:
                    updated++;
                    break;
            }
        }

        return Result<ContentSourceSyncOutcome>.Ok(new()
        {
            Accepted = accepted,
            InsertedIds = insertedIds,
            Added = added,
            Updated = updated,
            Restored = restored,
        });
    }
}
