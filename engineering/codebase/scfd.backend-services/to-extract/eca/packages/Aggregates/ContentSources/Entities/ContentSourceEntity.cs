using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.PostSources.Enums;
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

    /// <summary>Gets or sets the key of the publisher that runs the source.</summary>
    public required OrganizationKey ContentPublisherKey { get; set; }

    /// <summary>Gets or sets the source's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the source's type: the platform it publishes on.</summary>
    public required PostSourceType Type { get; set; }

    /// <summary>Gets or sets the absolute address the source is read from.</summary>
    public required string Url { get; set; }

    /// <summary>Gets or sets the way the source is read.</summary>
    public required PostSourceReadMethod ReadMethod { get; set; }

    /// <summary>Gets or sets whether the source is registered in this host.</summary>
    public required bool IsRegistered { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
