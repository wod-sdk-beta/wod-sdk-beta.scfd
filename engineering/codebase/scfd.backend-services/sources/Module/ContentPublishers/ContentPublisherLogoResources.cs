using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.ContentPublishers;

/// <summary>Loads the bundled logos of content publishers.</summary>
internal static class ContentPublisherLogoResources
{
    /// <summary>Loads a publisher's bundled SVG logo.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <returns>The logo's media type and bytes.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the publisher's logo resource is missing.</exception>
    public static FileContentSpec Load(string key)
    {
        using var stream = typeof(ContentPublisherLogoResources).Assembly.GetManifestResourceStream($"PublisherLogos.{key}.svg")
            ?? throw new InvalidOperationException($"The logo resource for publisher '{key}' is missing.");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);

        return new FileContentSpec
        {
            ContentType = ContentPublisherConstants.LogoContentType,
            Content = content,
        };
    }
}
