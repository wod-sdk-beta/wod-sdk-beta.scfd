using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents media from a post.</summary>
public sealed record PostMedia
{
    /// <summary>Gets the kind of media.</summary>
    public required MediaType Type { get; init; }

    /// <summary>Gets the source URL.</summary>
    public required string Url { get; init; }

    /// <summary>Gets the stored copy's file identifier, when available.</summary>
    /// <remarks>The identifier uses the standard hyphenated GUID form.</remarks>
    public string? FileRef { get; init; }

    /// <summary>Gets the content hash of the stored file.</summary>
    public string? Hash { get; init; }

    /// <summary>Gets the width in pixels.</summary>
    public int? Width { get; init; }

    /// <summary>Gets the height in pixels.</summary>
    public int? Height { get; init; }

    /// <summary>Gets the media's role, such as <c>cover</c>.</summary>
    public string? Role { get; init; }
}
