namespace WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;

/// <summary>Represents a content publisher.</summary>
public sealed record ContentPublisherModel
{
    /// <summary>Gets the publisher's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the publisher's key.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name.</summary>
    public required string Name { get; init; }

    /// <summary>Gets the publisher's description.</summary>
    public required string Description { get; init; }

    /// <summary>Gets the publisher's logo file identifier.</summary>
    public required Guid LogoFileId { get; init; }

    /// <summary>Gets whether the publisher is registered in this host.</summary>
    public required bool IsRegistered { get; init; }

    /// <summary>Gets when the publisher record was created.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Gets when the publisher was last saved.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }
}
