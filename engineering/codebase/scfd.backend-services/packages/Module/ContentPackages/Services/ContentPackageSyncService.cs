using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Locks.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

/// <summary>Provides the sync of every registered content package into the store, in one transaction.</summary>
internal sealed class ContentPackageSyncService(
    IEnumerable<ContentPackageDeclaration> declarations,
    IContentPublisherSyncService publishers,
    IContentSourceSyncService sources,
    IContentSourceCategorySyncService categories,
    ScfdDbContext db,
    IEnumerable<IContentPackageSyncHook> hooks,
    EligibleContentSources eligible,
    ILogger<ContentPackageSyncService> logger) : IContentPackageSyncService
{
    private const string RouteIndex = "ux_content_source_categories_source_route";

    /// <inheritdoc />
    public async Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
    {
        // One snapshot serves every step, so no step flattens the declarations again.
        IReadOnlyList<ContentPackageDeclaration> snapshot = [.. declarations];
        if (ContentPackageCompositionRules.Validate(snapshot) is { } invalid)
            return Result<ContentPackageSyncSummary>.Fail(
                ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Composition, invalid, null, null));

        ContentPackageDeclaration[] packages = [.. snapshot.Distinct<ContentPackageDeclaration>(ReferenceEqualityComparer.Instance)];
        if (packages.Length == 0)
        {
            eligible.Publish([]);
            return Result<ContentPackageSyncSummary>.Ok(new ContentPackageSyncSummary());
        }

        var publisherSpecs = packages.SelectMany(package => package.ContentPublishers).ToArray();
        var sourceSpecs = packages.SelectMany(package => package.ContentSources).ToArray();
        // The same binding listed twice is one binding.
        var bindings = packages.SelectMany(package => package.CategoryBindings ?? [])
            .DistinctBy(binding => (binding.ContentSourceKey, binding.ExternalCategoryType)).ToArray();

        // Logos go to Files before the transaction: no out-of-process call holds the transaction open.
        if ((await publishers.UploadLogosAsync(publisherSpecs, cancellationToken))
            .IsFailure(out var logoError, out var logos))
            return Result<ContentPackageSyncSummary>.Fail(logoError);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // One lock covers the whole sync, so hosts on one database sync one after another.
        await db.Database.AcquireTransactionLocksAsync([AdvisoryLocks.ContentPackageSyncKey], cancellationToken);

        var publisherPlan = await publishers.PlanAsync(publisherSpecs, logos, cancellationToken);
        if ((await publishers.ApplyAsync(publisherPlan, cancellationToken)).IsFailure(out var publisherError, out var publisherOutcome))
            return Result<ContentPackageSyncSummary>.Fail(publisherError);

        if ((await sources.PlanAsync(sourceSpecs, publisherOutcome.StoredIds, cancellationToken)).IsFailure(out var planError, out var sourcePlan))
            return Result<ContentPackageSyncSummary>.Fail(planError);
        if ((await sources.ApplyAsync(sourcePlan, cancellationToken)).IsFailure(out var sourceError, out var sourceOutcome))
            return Result<ContentPackageSyncSummary>.Fail(sourceError);

        if (categories.Plan(bindings, sourceOutcome.Accepted).IsFailure(out var bindingError, out var categoryPlan))
            return Result<ContentPackageSyncSummary>.Fail(bindingError);
        if ((await categories.ApplyAsync(categoryPlan, cancellationToken)).IsFailure(out var categoryError, out var categoryOutcome))
            return Result<ContentPackageSyncSummary>.Fail(categoryError);

        var summary = new ContentPackageSyncSummary
        {
            ContentPublishersAdded = publisherOutcome.Added,
            ContentPublishersUpdated = publisherOutcome.Updated,
            ContentPublishersRestored = publisherOutcome.Restored,
            ContentSourcesAdded = sourceOutcome.Added,
            ContentSourcesUpdated = sourceOutcome.Updated,
            ContentSourcesRestored = sourceOutcome.Restored,
            CategoriesAdded = categoryOutcome.Added,
            CategoriesUpdated = categoryOutcome.Updated,
            AddedContentSourceIds = sourceOutcome.InsertedIds,
            AcceptedContentSourceIds = [.. sourceOutcome.Accepted.Values.Select(source => source.Id)],
        };
        foreach (var hook in hooks)
        {
            if (await hook.OnAppliedAsync(summary, cancellationToken) is Result.Failure { Error: var hookError })
                return Result<ContentPackageSyncSummary>.Fail(
                    ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Settings, hookError, null, null));
        }

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        catch (PostgresException exception) when (exception is { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: RouteIndex })
        {
            // The route check is deferred, so only the commit can find two categories of one source on one route.
            return Result<ContentPackageSyncSummary>.Fail(ContentPackageSyncErrors.CauseFailed(
                ContentPackageSyncStageType.Commit, ContentSourceCategoryErrors.RangeRouteTaken(), null, null));
        }
        catch (Exception exception) when (exception is not PostgresException)
        {
            // A lost acknowledgement leaves the commit unproven either way; the outcome is logged, never retried.
            logger.CommitOutcomeUnknown(exception.GetType().Name);
            throw;
        }

        eligible.Publish(summary.AcceptedContentSourceIds);
        return Result<ContentPackageSyncSummary>.Ok(summary);
    }
}
