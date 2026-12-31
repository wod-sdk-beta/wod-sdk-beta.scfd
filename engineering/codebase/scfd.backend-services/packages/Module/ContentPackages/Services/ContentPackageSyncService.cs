using Microsoft.Extensions.Logging;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.EntityFrameworkCore.Locks.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;

/// <summary>Provides the sync of every registered content package into the store, in one transaction.</summary>
internal sealed class ContentPackageSyncService(
    IEnumerable<ContentPackageDeclaration> declarations,
    IEnumerable<PipelinePlanDeclaration> pipelinePlans,
    IContentPublisherSyncService publishers,
    IContentSourceSyncService sources,
    IContentSourceCategorySyncService categories,
    PipelinePlanSyncService pipelines,
    SourceReaders readers,
    IEnumerable<IStepBroker> steps,
    ScfdDbContext db,
    IEnumerable<IContentPackageSyncHook> hooks,
    EligibleContentSources eligible,
    IUtcClock clock,
    ILogger<ContentPackageSyncService> logger) : IContentPackageSyncService
{
    /// <inheritdoc />
    public async Task<Result<ContentPackageSyncSummary>> SyncAsync(CancellationToken cancellationToken = default)
    {
        // One snapshot serves every step, so no step flattens the declarations again.
        IReadOnlyList<ContentPackageDeclaration> snapshot = [.. declarations];
        IReadOnlyList<PipelinePlanDeclaration> plans = [.. pipelinePlans];
        if ((ContentPackageCompositionRules.Validate(snapshot) ?? PipelinePlanRules.Validate(plans, snapshot, clock.UtcNow)) is { } invalid)
            return Result<ContentPackageSyncSummary>.Fail(
                ContentPackageSyncErrors.CauseFailed(ContentPackageSyncStageType.Composition, invalid, null, null));
        if (SourceReaderRules.Validate(readers, [.. steps], snapshot) is { } misread)
            return Result<ContentPackageSyncSummary>.Fail(misread);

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
            .DistinctBy(binding => (binding.ContentSourceKey, binding.ExternalCategoryType, binding.CategorySetKey)).ToArray();

        // Logos go to Files before the transaction: no out-of-process call holds the transaction open.
        if ((await publishers.UploadLogosAsync(publisherSpecs, cancellationToken))
            .IsFailure(out var logoError, out var logos))
            return Result<ContentPackageSyncSummary>.Fail(logoError);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        // One lock covers the whole sync, so hosts on one database sync one after another.
        await db.Database.AcquireTransactionLocksAsync([AdvisoryLocks.ContentPackageSyncKey], cancellationToken);

        if ((await publishers.SyncAsync(publisherSpecs, logos, cancellationToken))
            .IsFailure(out var publisherError, out var publisherOutcome))
            return Result<ContentPackageSyncSummary>.Fail(publisherError);
        if (await publishers.SyncTextsAsync(packages, publisherOutcome.StoredIds, cancellationToken) is Result.Failure { Error: var textError })
            return Result<ContentPackageSyncSummary>.Fail(textError);

        if ((await sources.SyncAsync(sourceSpecs, publisherOutcome.StoredIds, cancellationToken))
            .IsFailure(out var sourceError, out var sourceOutcome))
            return Result<ContentPackageSyncSummary>.Fail(sourceError);

        if ((await categories.SyncAsync(bindings, sourceOutcome.Accepted, cancellationToken))
            .IsFailure(out var categoryError, out var categoryOutcome))
            return Result<ContentPackageSyncSummary>.Fail(categoryError);

        var summary = new ContentPackageSyncSummary
        {
            ContentPublishersAdded = publisherOutcome.Added,
            ContentPublishersUpdated = publisherOutcome.Updated,
            ContentSourcesAdded = sourceOutcome.Added,
            ContentSourcesUpdated = sourceOutcome.Updated,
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

        // Last, because the source's adapter reads the settings the hook seeds.
        if ((await pipelines.SyncAsync(plans, sourceOutcome.Accepted, cancellationToken))
            .IsFailure(out var pipelineError, out var pipelineOutcome))
            return Result<ContentPackageSyncSummary>.Fail(pipelineError);

        summary = summary with
        {
            PipelineTargetsAdded = pipelineOutcome.Added,
            PipelineTargetsUpdated = pipelineOutcome.Updated,
            UndeclaredPipelineTargets = pipelineOutcome.Undeclared,
        };

        // Checked outside the try: a cancelled start commits nothing and leaves no commit outcome to reconcile.
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        catch (PostgresException exception) when (exception is
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: PostgresContentSourceCategoryRepository.RouteConstraint })
        {
            // The route check is deferred, so only the commit can find two categories of one source on one route.
            return Result<ContentPackageSyncSummary>.Fail(ContentPackageSyncErrors.CauseFailed(
                ContentPackageSyncStageType.Commit, ContentSourceCategoryErrors.RangeRouteTaken(), null, null));
        }
        catch (Exception exception) when (exception is not PostgresException)
        {
            // A lost acknowledgement leaves the commit unproven either way; the outcome is logged, never retried.
            logger.CommitOutcomeUnknown(exception.GetType().Name);
            exception.Data[ContentPackageSyncLogExtensions.ReportedKey] = true;
            throw;
        }

        eligible.Publish(summary.AcceptedContentSourceIds);
        return Result<ContentPackageSyncSummary>.Ok(summary);
    }
}
