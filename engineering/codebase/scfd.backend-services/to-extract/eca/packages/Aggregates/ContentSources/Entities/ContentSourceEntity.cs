using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;

/// <summary>Represents a content source entity.</summary>
public sealed record ContentSourceEntity : IEntityWithId<Guid>, IHasKey<ContentSourceKey>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <inheritdoc />
    public required ContentSourceKey Key { get; set; }

    /// <summary>Gets or sets the identifier of the publisher that runs the source.</summary>
    public required Guid ContentPublisherId { get; set; }

    /// <summary>Gets or sets the key of the publisher that runs the source.</summary>
    public required OrganizationKey ContentPublisherKey { get; set; }

    /// <summary>Gets or sets the publisher that runs the source.</summary>
    public ContentPublisherEntity? ContentPublisher { get; set; }

    /// <summary>Gets or sets the source's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the platform the source publishes on; <c>Other</c> is any website.</summary>
    public required PlatformInstanceType PlatformInstanceType { get; set; }

    /// <summary>Gets or sets the address the source is read from.</summary>
    public required Uri Url { get; set; }

    /// <summary>Gets or sets the way the source is read.</summary>
    public required ContentSourceReadMethod ReadMethod { get; set; }

    /// <summary>Gets or sets whether the source is registered in this host.</summary>
    public required bool IsRegistered { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the source's categories.</summary>
    public ICollection<ContentSourceCategoryEntity> Categories { get; set; } = [];
}
