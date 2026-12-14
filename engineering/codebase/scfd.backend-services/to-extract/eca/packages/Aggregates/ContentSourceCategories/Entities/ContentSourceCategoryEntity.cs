using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;

/// <summary>Holds what every source's category row shares: the row, its source and its current route.</summary>
/// <remarks>Create the source's closed <see cref="ContentSourceCategoryEntity{TExternal}"/>.</remarks>
public abstract record ContentSourceCategoryEntity : IEntityWithId<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the identifier of the category's source.</summary>
    public required Guid ContentSourceId { get; set; }

    /// <summary>Gets or sets the key of the category's source, which tells the row's closed type.</summary>
    public required ContentSourceKey ContentSourceKey { get; set; }

    /// <summary>Gets or sets the category's source.</summary>
    public ContentSourceEntity? ContentSource { get; set; }

    /// <summary>Gets or sets the category's current route, which its source may move; the member keeps the row.</summary>
    public required string Route { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
