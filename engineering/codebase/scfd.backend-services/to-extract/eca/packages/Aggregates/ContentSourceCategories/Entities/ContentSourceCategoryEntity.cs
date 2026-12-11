using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;

/// <summary>
/// Represents one category of one content source. Both layers share one table;
/// the identity is (<see cref="ContentSourceKey"/>, <see cref="LayerType"/>, <see cref="Key"/>).
/// </summary>
public sealed record ContentSourceCategoryEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the key of the source the category belongs to. Both layers.</summary>
    public required ContentSourceKey ContentSourceKey { get; set; }

    /// <summary>Gets or sets the layer the category sits in: external or internal. Both layers.</summary>
    public required ContentSourceCategoryLayerType LayerType { get; set; }

    /// <summary>Gets or sets the category's key: the enum member name. Both layers.</summary>
    public required string Key { get; set; }

    /// <summary>Gets or sets the key of the parent internal category. Internal layer only; null for external.</summary>
    public string? ParentKey { get; set; }

    /// <summary>Gets or sets the route the category is read from. External layer only; null for internal.</summary>
    public string? Route { get; set; }

    /// <summary>Gets or sets the key of the internal leaf category the external one maps to. External layer only; null for internal.</summary>
    public string? InternalKey { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
