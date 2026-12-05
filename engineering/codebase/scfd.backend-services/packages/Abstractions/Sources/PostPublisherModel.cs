namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a publisher of sources, such as a company whose channels or branches are its sources.</summary>
public sealed record PostPublisherModel
{
    /// <summary>Gets the publisher's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets the publisher's key, lowercase snake_case and unique among publishers; selectors match a publisher by it.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name, unique among publishers without regard to case.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is.</summary>
    public string? Description { get; init; }

    /// <summary>Gets whether the publisher was declared.</summary>
    public required bool IsDeclared { get; init; }

    /// <summary>Gets when the publisher was declared.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Gets when the publisher was last saved; null for one nothing saved since the store began keeping the time.</summary>
    public DateTimeOffset? UpdatedAt { get; init; }
}
