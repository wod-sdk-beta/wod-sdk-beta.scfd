using System.Text.Json.Serialization;

namespace WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;

/// <summary>Represents the publisher a caller wants declared; declaring a taken key or name returns that publisher
/// unchanged, the key's holder first.</summary>
public sealed record PostPublisherSpec
{
    /// <summary>Gets the publisher's key, lowercase snake_case (no hyphen, no <c>/</c>) within
    /// <see cref="PostPublisherConstants.MaxKeyLength"/>; a registry passes its own publisher or site id. A missing or
    /// blank key is refused.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the publisher's name, 1 to <see cref="PostPublisherConstants.MaxNameLength"/> characters after
    /// trimming.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is, at most <see cref="PostPublisherConstants.MaxDescriptionLength"/> characters,
    /// or null when nothing is said.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required string? Description { get; init; }
}
