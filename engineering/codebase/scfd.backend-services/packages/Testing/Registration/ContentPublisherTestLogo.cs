using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds a logo for test publisher declarations.</summary>
public static class ContentPublisherTestLogo
{
    /// <summary>Gets the test publisher's SVG logo.</summary>
    public static FileContentSpec Svg { get; } = new()
    {
        ContentType = ContentPublisherConstants.LogoContentType,
        Content = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16"><rect width="16" height="16" fill="#234258"/></svg>"""u8.ToArray(),
    };
}
