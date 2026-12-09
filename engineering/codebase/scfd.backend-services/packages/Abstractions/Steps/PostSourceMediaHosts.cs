using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents the external image hosts and copy allowance for a post source.</summary>
/// <remarks>A source that declares none copies only the images served from its own host. The declaration widens where a
/// copy may come from; it never relaxes the scheme, port, credential, public-address, redirect or size checks.</remarks>
public sealed record PostSourceMediaHosts
{
    /// <summary>Gets the registrable domains, lower-case with no scheme and no leading dot, whose host or any subdomain
    /// serves the source's post images, such as <c>olxcdn.com</c>.</summary>
    public required IReadOnlyList<string> Domains { get; init; }

    /// <summary>Gets how many of a post's first image positions are copied.</summary>
    public int Limit { get; init; } = PostSourceConstants.MaxPostImages;

    /// <summary>Gets the least gap between these copies' requests to one image host.</summary>
    public TimeSpan MinDelay { get; init; } = TimeSpan.FromSeconds(2);
}
