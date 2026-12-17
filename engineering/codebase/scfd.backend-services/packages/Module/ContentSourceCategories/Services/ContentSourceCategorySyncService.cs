using System.Reflection;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;

using RangeRead = Result<IReadOnlyList<UpsertOutcomeModel<Guid>>, IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Provides the sync of each bound source's external category members into the store.</summary>
internal sealed class ContentSourceCategorySyncService(IContentSourceCategoryRepository categories, TimeProvider clock)
    : IContentSourceCategorySyncService
{
    private static readonly MethodInfo InputsOfBinding =
        typeof(ContentSourceCategorySyncService).GetMethod(nameof(InputsOf), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <inheritdoc />
    public Result<ContentSourceCategorySyncPlan> Plan(
        IReadOnlyList<ContentSourceCategoryBinding> bindings,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(sources);

        var now = clock.GetUtcNow();
        List<ContentSourceCategoryEntity> inputs = [];
        foreach (var binding in bindings)
        {
            // A source comes only from the source range's answer, so a category never lands on a stale row.
            if (!sources.TryGetValue(binding.ContentSourceKey, out var source))
                return Result<ContentSourceCategorySyncPlan>.Fail(ContentPackageSyncErrors.CauseFailed(
                    ContentPackageSyncStageType.Categories,
                    ContentSourceCategoryErrors.BindingSourceNotStored(binding.ContentSourceKey.Value),
                    binding.ContentSourceKey,
                    null));

            inputs.AddRange((IEnumerable<ContentSourceCategoryEntity>)
                InputsOfBinding.MakeGenericMethod(binding.ExternalCategoryType).Invoke(null, [source, now])!);
        }

        return Result<ContentSourceCategorySyncPlan>.Ok(new ContentSourceCategorySyncPlan { Inputs = inputs });
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceCategorySyncOutcome>> ApplyAsync(
        ContentSourceCategorySyncPlan plan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);

        if (plan.Inputs.Count == 0)
            return Result<ContentSourceCategorySyncOutcome>.Ok(new ContentSourceCategorySyncOutcome());

        var read = ContentRangeOutcomes.Read(
            await categories.UpsertRangeAsync(plan.Inputs, UpsertRangeOptions.Default, cancellationToken), plan.Inputs.Count);
        if (read is RangeRead.Failure { Error: var failures })
            return Result<ContentSourceCategorySyncOutcome>.Fail(ContentPackageSyncErrors.RangeFailed(
                ContentPackageSyncStageType.Categories, failures, ContentRangeOutcomes.FirstFailed(failures, plan.Inputs)?.ContentSourceKey, null));

        var outcomes = ((RangeRead.Success)read).Value;

        return Result<ContentSourceCategorySyncOutcome>.Ok(new ContentSourceCategorySyncOutcome
        {
            Added = outcomes.Count(outcome => outcome.ActionType == UpsertActionType.Inserted),
            Updated = outcomes.Count(outcome => outcome.ActionType == UpsertActionType.Updated),
        });
    }

    private static List<ContentSourceCategoryEntity> InputsOf<TExternal>(ContentSourceEntity source, DateTimeOffset now)
        where TExternal : struct, Enum =>
    [
        .. Enum.GetValues<TExternal>().Distinct()
            .Where(member => EnumRoutes<TExternal>.RouteOf(member) is not null)
            .Select(member => new ContentSourceCategoryEntity<TExternal>(source, member) { CreatedAt = now, UpdatedAt = now }),
    ];
}
