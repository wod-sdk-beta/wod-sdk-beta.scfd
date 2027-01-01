using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

/// <summary>Holds what every source's category row shares: the row, its source and its current route.</summary>
/// <remarks>Create the source's closed <see cref="ContentSourceCategoryEntity{TExternal}"/>.</remarks>
internal abstract record ContentSourceCategoryEntity
    : IEntityWithId<Guid>, IHasKey<ContentSourceCategoryKey>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <inheritdoc />
    public ContentSourceCategoryKey Key => new(ContentSourceKey, ExternalKey);

    /// <summary>Gets the identifier of the category's source.</summary>
    public required Guid ContentSourceId { get; init; }

    /// <summary>Gets the key of the category's source, which tells the row's closed type.</summary>
    public required ContentSourceKey ContentSourceKey { get; init; }

    /// <summary>Gets or sets the category's source.</summary>
    public ContentSourceEntity? ContentSource { get; set; }

    /// <summary>Gets the declaration's name for the enum the member belongs to; null until a sync records it.</summary>
    public string? CategorySetKey { get; init; }

    /// <summary>Gets or sets the current route, which its source may move; null when the member declares none.</summary>
    public required string? Route { get; set; }

    /// <summary>Gets the external member name used in the source's unique category key.</summary>
    internal abstract string ExternalKey { get; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
