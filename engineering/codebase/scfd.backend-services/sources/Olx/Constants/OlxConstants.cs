namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;

/// <summary>Holds OLX Uzbekistan's identifiers.</summary>
public static class OlxConstants
{
    /// <summary>Holds the key of OLX.uz's organization, brand and publisher.</summary>
    public const string OrganizationKey = "olx_uz";

    /// <summary>Holds the key of the content source for OLX.uz's website.</summary>
    public const string SourceKey = "olx_uz_website";

    /// <summary>Holds the URL of OLX.uz's website, which <see cref="SourceKey"/> is read from.</summary>
    public static readonly Uri WebsiteUrl = new("https://www.olx.uz/");
}
