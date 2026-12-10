using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the external image hosts and copy allowance for a post source.</summary>
/// <remarks>Without a declaration a source copies from its own host only; it never relaxes the copy checks.</remarks>
public sealed record PostSourceMediaHosts
{
    /// <summary>Gets the registrable domains serving the source's images, such as <c>olxcdn.com</c>.</summary>
    public required IReadOnlyList<string> Domains { get; init; }

    /// <summary>Gets how many of a post's first image positions are copied.</summary>
    public int Limit { get; init; } = PostMediaCopyConstants.MaxImagesPerPost;

    /// <summary>Gets the least gap between these copies' requests to one image host.</summary>
    public TimeSpan MinDelay { get; init; } = TimeSpan.FromSeconds(2);
}
