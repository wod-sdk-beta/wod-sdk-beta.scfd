using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

/// <summary>Represents a content publisher entity.</summary>
internal sealed record ContentPublisherEntity : IEntityWithId<Guid>, IHasKey<OrganizationKey>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; init; }

    /// <inheritdoc />
    public required OrganizationKey Key { get; init; }

    /// <summary>Gets or sets the publisher's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the publisher's description.</summary>
    public required string Description { get; set; }

    /// <summary>Gets or sets the publisher's logo file identifier.</summary>
    public required Guid LogoFileId { get; set; }

    /// <summary>Gets or sets whether the publisher is registered in this host.</summary>
    public required bool IsRegistered { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }

    /// <summary>Gets or sets the sources the publisher runs.</summary>
    public ICollection<ContentSourceEntity> ContentSources { get; set; } = [];
}
