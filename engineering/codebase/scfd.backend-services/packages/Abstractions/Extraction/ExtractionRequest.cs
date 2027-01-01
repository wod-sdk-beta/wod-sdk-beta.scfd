namespace WoD.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents what an extractor needs beside the capture: the default kind.</summary>
public sealed record ExtractionRequest
{
    /// <summary>Gets the source's default kind, such as <see cref="PostType.Event"/> for an events site.</summary>
    public PostType? DefaultType { get; init; }
}
