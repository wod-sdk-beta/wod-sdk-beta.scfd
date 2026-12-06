using WoW.Two.Sdk.Beta.Be.Data.Abstractions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;

/// <summary>Represents a publisher of post sources, whose channels or branches are its sources.</summary>
public sealed record PostPublisherEntity : IKeyedEntity<Guid>, ICreatedTimeAuditable, IUpdatedTimeAuditable
{
    /// <summary>Gets or sets the publisher's identifier.</summary>
    public required Guid Id { get; set; }

    /// <summary>Gets or sets the publisher's key, lowercase snake_case and unique among publishers.</summary>
    public required string Key { get; set; }

    /// <summary>Gets or sets the publisher's name, unique among publishers without regard to case.</summary>
    public required string Name { get; set; }

    /// <summary>Gets or sets what the publisher is; never blank.</summary>
    public required string Description { get; set; }

    /// <summary>Gets or sets whether the publisher was declared.</summary>
    public required bool IsDeclared { get; set; }

    /// <summary>Gets or sets when the publisher was declared.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets when the publisher was last saved.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
