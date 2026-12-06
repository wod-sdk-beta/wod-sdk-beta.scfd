namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

/// <summary>Represents the publisher a host wants declared; declaring a taken key or name returns that publisher
/// unchanged, the key's holder first. No HTTP route takes it.</summary>
public sealed record PostPublisherSpec
{
    /// <summary>Gets the publisher's key, lowercase snake_case (no hyphen, no <c>/</c>) within
    /// <see cref="PostPublisherConstants.MaxKeyLength"/>; a registry passes its own publisher or site id. A missing or
    /// blank key is refused.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name, 1 to <see cref="PostPublisherConstants.MaxNameLength"/> characters after
    /// trimming.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is, in one line: 1 to <see cref="PostPublisherConstants.MaxDescriptionLength"/>
    /// characters after trimming. A missing or blank description is refused.</summary>
    public required string Description { get; init; }
}
