using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;

/// <summary>Represents the category rows a sync adds and the rows whose route it updates; it deletes none.</summary>
internal sealed record ContentSourceCategorySyncPlan
{
    /// <summary>Gets a row for each bound enum member the store does not hold yet.</summary>
    public IReadOnlyList<ContentSourceCategoryEntity> Added { get; init; } = [];

    /// <summary>Gets the stored rows whose member's route changed.</summary>
    public IReadOnlyList<ContentSourceCategoryEntity> Updated { get; init; } = [];

    /// <summary>Gets whether the sync writes no category.</summary>
    public bool IsEmpty => Added.Count + Updated.Count == 0;
}
