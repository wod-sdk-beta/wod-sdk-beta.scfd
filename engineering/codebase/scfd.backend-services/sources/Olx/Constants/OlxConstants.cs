namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

/// <summary>Holds OLX Uzbekistan's identifiers.</summary>
public static class OlxConstants
{
    /// <summary>Holds the key of the post source for OLX.uz's website: the publisher key <c>olx_uz</c>, an underscore and
    /// the source's own name.</summary>
    public const string SourceKey = "olx_uz_website";

    /// <summary>Holds the URL of OLX.uz's website, the address the <see cref="SourceKey"/> source is read
    /// from.</summary>
    public static readonly Uri WebsiteUrl = new("https://www.olx.uz/");
}
