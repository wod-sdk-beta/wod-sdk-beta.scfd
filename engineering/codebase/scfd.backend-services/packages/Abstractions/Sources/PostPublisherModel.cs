namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a publisher of sources in a container, such as a publisher whose channels or branches are its
/// sources.</summary>
public sealed record PostPublisherModel
{
    /// <summary>Gets the publisher's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the publisher's key, lowercase snake_case and unique among publishers; selectors match a publisher by it.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name, unique in its container without regard to case.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is.</summary>
    public string? Description { get; init; }
}
