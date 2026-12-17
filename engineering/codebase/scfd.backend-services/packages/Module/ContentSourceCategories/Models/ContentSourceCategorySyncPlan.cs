using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;

/// <summary>Represents the category range a sync writes: a row for every routed member of every bound enum.</summary>
internal sealed record ContentSourceCategorySyncPlan
{
    /// <summary>Gets one proposed row per routed member, in binding order, under its source's stored id.</summary>
    public IReadOnlyList<ContentSourceCategoryEntity> Inputs { get; init; } = [];
}
