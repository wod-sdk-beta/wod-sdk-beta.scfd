using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Services;

/// <summary>Provides the sync of each bound source's external category members into the store.</summary>
internal sealed class ContentSourceCategorySyncService(IContentSourceCategoryRepository categories, IUtcClock clock)
    : IContentSourceCategorySyncService
{
    private static readonly MethodInfo InputsOfBinding =
        typeof(ContentSourceCategorySyncService).GetMethod(nameof(InputsOf), BindingFlags.NonPublic | BindingFlags.Static)!;

    /// <inheritdoc />
    public async Task<Result<ContentSourceCategorySyncOutcome>> SyncAsync(
        IReadOnlyList<ContentSourceCategoryBinding> bindings,
        IReadOnlyDictionary<ContentSourceKey, ContentSourceEntity> sources,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(sources);

        var now = clock.UtcNow;
        List<ContentSourceCategoryEntity> inputs = [];
        foreach (var binding in bindings)
        {
            // A source comes only from the source range's answer, so a category never lands on a stale row.
            if (!sources.TryGetValue(binding.ContentSourceKey, out var source))
                return Result<ContentSourceCategorySyncOutcome>.Fail(ContentPackageSyncErrors.CauseFailed(
                    ContentPackageSyncStageType.Categories,
                    ContentSourceCategoryErrors.BindingSourceNotStored(binding.ContentSourceKey.Value),
                    binding.ContentSourceKey,
                    null));

            inputs.AddRange((IEnumerable<ContentSourceCategoryEntity>)
                InputsOfBinding.MakeGenericMethod(binding.ExternalCategoryType).Invoke(null, [source, now])!);
        }

        if ((await ContentRangeOutcomes.UpsertRangeAsync(categories, inputs, ContentPackageSyncStageType.Categories,
                static category => (category.ContentSourceKey, null), cancellationToken)).IsFailure(out var error, out var range))
            return Result<ContentSourceCategorySyncOutcome>.Fail(error);

        return Result<ContentSourceCategorySyncOutcome>.Ok(new() { Added = range.InsertedIds.Count, Updated = range.Updated });
    }

    private static List<ContentSourceCategoryEntity> InputsOf<TExternal>(ContentSourceEntity source, DateTimeOffset now)
        where TExternal : struct, Enum =>
    [
        .. Enum.GetValues<TExternal>().Distinct()
            .Where(member => EnumRoutes<TExternal>.RouteOf(member) is not null)
            .Select(member => new ContentSourceCategoryEntity<TExternal>(source, member) { Id = Guid.CreateVersion7(now) }),
    ];
}
