using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;

/// <summary>Represents a publisher of post sources, such as a company whose channels or branches are its sources.</summary>
public sealed record PostPublisherModel
{
    /// <summary>Gets the publisher's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the publisher's key, lowercase snake_case and unique among publishers; selectors match a publisher by it.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name, unique among publishers without regard to case.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is, or null when nothing is said; the wire always carries it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string? Description { get; init; }

    /// <summary>Gets whether the publisher was declared.</summary>
    public required bool IsDeclared { get; init; }

    /// <summary>Gets when the publisher was declared.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Gets when the publisher was last saved.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }
}
