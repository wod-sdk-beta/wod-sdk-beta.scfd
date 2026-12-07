using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;

/// <summary>Represents a post publisher entity.</summary>
public sealed record PostPublisherEntity : IEntityWithId<Guid>, IHasKey, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <inheritdoc />
    public required Guid Id { get; set; }

    /// <inheritdoc />
    public required string Key { get; set; }

    /// <summary>Gets or sets the publisher's name.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets the publisher's description.</summary>
    public required string Description { get; set; }

    /// <summary>Gets or sets the publisher's logo file identifier.</summary>
    public Guid? LogoFileId { get; set; }

    /// <summary>Gets or sets whether the publisher is registered in this host.</summary>
    public required bool IsRegistered { get; set; }

    /// <inheritdoc />
    public DateTimeOffset CreatedAt { get; set; }

    /// <inheritdoc />
    public DateTimeOffset UpdatedAt { get; set; }
}
