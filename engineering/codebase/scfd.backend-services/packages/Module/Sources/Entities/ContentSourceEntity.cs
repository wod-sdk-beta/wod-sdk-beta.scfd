using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

/// <summary>Represents a content source entity.</summary>
internal sealed record ContentSourceEntity : IEntityWithId<Guid>, IHasKey<ContentSourceKey>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <inheritdoc />
    public required ContentSourceKey Key { get; init; }

    /// <summary>Gets the identifier of the publisher that runs the source.</summary>
    public required Guid ContentPublisherId { get; init; }

    /// <summary>Gets the key of the publisher that runs the source.</summary>
    public required OrganizationKey ContentPublisherKey { get; init; }

    /// <summary>Gets or sets the publisher that runs the source.</summary>
    public ContentPublisherEntity? ContentPublisher { get; set; }

    /// <summary>Gets or sets the source's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets the platform the source publishes on; <c>Other</c> is any website.</summary>
    public required PlatformInstanceType PlatformInstanceType { get; init; }

    /// <summary>Gets the address the source is read from.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets or sets the way the source is read.</summary>
    public required ContentSourceReadMethod ReadMethod { get; set; }

    /// <summary>Gets or sets whether the source is registered in this host.</summary>
    public required bool IsRegistered { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the source's operator settings when present and loaded.</summary>
    public ContentSourceSettingsEntity? Settings { get; set; }

    /// <summary>Gets or sets the source's categories.</summary>
    public ICollection<ContentSourceCategoryEntity> Categories { get; set; } = [];
}
