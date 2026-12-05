namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a request to declare a publisher of sources; declaring a taken key or name returns that publisher
/// unchanged, the key's holder first.</summary>
public sealed record PostPublisherDeclaration
{
    /// <summary>Gets the publisher's key, a slug of lowercase letters, digits and inner hyphens within
    /// <see cref="PostSourceConstants.MaxPostPublisherKeyLength"/>; a registry passes its own publisher or site id. Omitted
    /// or blank, the key is derived from the name and takes a number when another publisher holds it.</summary>
    public string? Key { get; init; }

    /// <summary>Gets the publisher's name, 1–200 characters after trimming.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is, at most <see cref="PostSourceConstants.MaxPostPublisherDescriptionLength"/> characters.</summary>
    public string? Description { get; init; }
}
