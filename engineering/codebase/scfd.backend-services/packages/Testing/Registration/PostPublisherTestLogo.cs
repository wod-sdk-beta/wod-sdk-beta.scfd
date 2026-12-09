using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Holds a logo for test publisher declarations.</summary>
public static class PostPublisherTestLogo
{
    /// <summary>Gets the test publisher's SVG logo.</summary>
    public static FileContentSpec Svg { get; } = new()
    {
        ContentType = PostPublisherConstants.LogoContentType,
        Content = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16"><rect width="16" height="16" fill="#234258"/></svg>"""u8.ToArray(),
    };
}
