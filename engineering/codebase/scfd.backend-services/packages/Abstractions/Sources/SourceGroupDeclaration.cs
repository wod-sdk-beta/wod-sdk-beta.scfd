namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents a request to declare a group of sources in a container; declaring a taken name returns that
/// group, with the short name filled in only when it had none.</summary>
public sealed record SourceGroupDeclaration
{
    /// <summary>Gets the container the group belongs to.</summary>
    public required Guid ContainerId { get; init; }

    /// <summary>Gets the group's name, 1–200 characters after trimming.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the group is, at most <see cref="SourceConstants.MaxGroupDescriptionLength"/> characters.</summary>
    public string? Description { get; init; }

    /// <summary>Gets the group's short display name, trimmed, at most <see cref="SourceConstants.MaxGroupShortNameLength"/>
    /// characters; blank is none. A new group takes it, and a taken name takes it only while its stored short name is
    /// null: a declaration never overwrites one.</summary>
    public string? ShortName { get; init; }
}
