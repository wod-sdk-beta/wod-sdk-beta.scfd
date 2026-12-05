namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a request to declare a publisher of sources; declaring a taken name returns that publisher
/// unchanged.</summary>
public sealed record PostPublisherDeclaration
{

    /// <summary>Gets the publisher's name, 1–200 characters after trimming.</summary>
    public required string Name { get; init; }

    /// <summary>Gets what the publisher is, at most <see cref="SourceConstants.MaxPostPublisherDescriptionLength"/> characters.</summary>
    public string? Description { get; init; }
}
