namespace WoW.Two.Sdk.Beta.Be.Harvest.Sources;

/// <summary>Represents a change to a group's short display name; the group's name is its identity and stays.</summary>
public sealed record SourceGroupUpdate
{
    /// <summary>Gets the short display name, trimmed, at most <see cref="SourceConstants.MaxGroupShortNameLength"/>
    /// characters; null or blank clears it, so the console shows the group's name again.</summary>
    public string? ShortName { get; init; }
}
