using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Repositories;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Services;

/// <summary>Provides the sync of each bound source's external category members into the store.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Registration/README.md</c>.</remarks>
public sealed class ContentSourceCategorySyncService(IEnumerable<ContentPackageDeclaration> declarations,
    IContentSourceRepository sources, IContentSourceCategoryRepository categories, TimeProvider clock) : IContentSourceCategorySyncService
{
    private static readonly MethodInfo PlanOfBinding =
        typeof(ContentSourceCategorySyncService).GetMethod(nameof(PlanOf), BindingFlags.NonPublic | BindingFlags.Static)!;

    private readonly ContentSourceCategoryBinding[] declared =
        [.. declarations.SelectMany(declaration => declaration.CategoryBindings).DistinctBy(binding => binding.ContentSourceKey)];

    /// <inheritdoc />
    public async Task<ContentSourceCategorySyncPlan> PlanAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        List<ContentSourceCategoryEntity> added = [], updated = [];
        foreach (var binding in declared)
        {
            // A source the source sync left unwritten has no row yet, so its categories wait for it.
            if (await sources.GetByKeyAsync(binding.ContentSourceKey, cancellationToken) is not { } source)
                continue;
            var stored = await categories.GetBySourceIdAsync(source.Id, cancellationToken);
            var plan = (ContentSourceCategorySyncPlan)PlanOfBinding.MakeGenericMethod(binding.ExternalCategoryType).Invoke(null, [source, stored, now])!;
            added.AddRange(plan.Added);
            updated.AddRange(plan.Updated);
        }

        return new ContentSourceCategorySyncPlan { Added = added, Updated = updated };
    }

    /// <inheritdoc />
    public async Task<Result> ApplyAsync(ContentSourceCategorySyncPlan plan, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Added.Count > 0 && await categories.CreateRangeAsync(plan.Added, cancellationToken) is Result.Failure failed)
            return failed;
        if (plan.Updated.Count > 0 && await categories.UpdateRangeAsync(plan.Updated, cancellationToken) is Result.Failure failure)
            return failure;
        return Result.Ok();
    }

    private static ContentSourceCategorySyncPlan PlanOf<TExternal>(ContentSourceEntity source, IReadOnlyList<ContentSourceCategoryEntity> stored, DateTimeOffset now)
        where TExternal : struct, Enum
    {
        var rows = stored.OfType<ContentSourceCategoryEntity<TExternal>>().ToDictionary(row => row.External);
        List<ContentSourceCategoryEntity> added = [], updated = [];
        foreach (var member in Enum.GetValues<TExternal>().Distinct())
        {
            if (EnumRoutes<TExternal>.RouteOf(member) is not { } route)
                continue;
            if (!rows.TryGetValue(member, out var row))
                added.Add(new ContentSourceCategoryEntity<TExternal>(source, member) { CreatedAt = now, UpdatedAt = now });
            else if (!string.Equals(row.Route, route, StringComparison.Ordinal))
                updated.Add(row with { Route = route, UpdatedAt = now });
        }

        return new ContentSourceCategorySyncPlan { Added = added, Updated = updated };
    }
}
