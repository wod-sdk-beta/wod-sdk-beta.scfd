using WoD.Sdk.Beta.Be.Data.Sessions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Services;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentPackages.Services;

/// <summary>Provides the sync of every registered content package into the store, in one transaction.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Registration/README.md</c>.</remarks>
public sealed class ContentPackageSyncService(IContentPublisherSyncService publishers, IContentSourceSyncService sources,
    IContentSourceCategorySyncService categories, IDataSession session, IEnumerable<IContentPackageSyncHook> hooks) : IContentPackageSyncService
{
    /// <inheritdoc />
    public async Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
    {
        // Logos go to Files before the transaction: no out-of-process call holds the transaction open.
        var logos = await publishers.UploadLogosAsync(cancellationToken);
        if (logos is Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Failure { Error: var uploadError })
            return Result<ContentPackageSyncSummary>.Fail(uploadError);

        await using var unit = await session.BeginAsync(cancellationToken);
        foreach (var hook in hooks)
            await hook.OnBegunAsync(cancellationToken);

        var publisherPlan = await publishers.PlanAsync(((Result<IReadOnlyDictionary<OrganizationKey, Guid>>.Success)logos).Value, cancellationToken);
        if (await publishers.ApplyAsync(publisherPlan, cancellationToken) is Result.Failure { Error: var publisherError })
            return Result<ContentPackageSyncSummary>.Fail(publisherError);
        var sourcePlan = await sources.PlanAsync(cancellationToken);
        if (await sources.ApplyAsync(sourcePlan, cancellationToken) is Result.Failure { Error: var sourceError })
            return Result<ContentPackageSyncSummary>.Fail(sourceError);
        var categoryPlan = await categories.PlanAsync(cancellationToken);
        if (await categories.ApplyAsync(categoryPlan, cancellationToken) is Result.Failure { Error: var categoryError })
            return Result<ContentPackageSyncSummary>.Fail(categoryError);

        var summary = new ContentPackageSyncSummary
        {
            ContentPublishersAdded = publisherPlan.Added.Count,
            ContentPublishersUpdated = publisherPlan.Updated.Count,
            ContentPublishersRetired = publisherPlan.Retired.Count,
            ContentPublishersRestored = publisherPlan.Restored.Count,
            ContentSourcesAdded = sourcePlan.Added.Count,
            ContentSourcesUpdated = sourcePlan.Updated.Count,
            ContentSourcesRetired = sourcePlan.Retired.Count,
            ContentSourcesRestored = sourcePlan.Restored.Count,
            CategoriesAdded = categoryPlan.Added.Count,
            CategoriesUpdated = categoryPlan.Updated.Count,
            AddedContentSourceIds = [.. sourcePlan.Added.Select(source => source.Id)],
            Conflicts = sourcePlan.Conflicts,
        };
        foreach (var hook in hooks)
        {
            if (await hook.OnAppliedAsync(summary, cancellationToken) is Result.Failure { Error: var hookError })
                return Result<ContentPackageSyncSummary>.Fail(hookError);
        }

        await unit.CompleteAsync(cancellationToken);
        return Result<ContentPackageSyncSummary>.Ok(summary);
    }
}
