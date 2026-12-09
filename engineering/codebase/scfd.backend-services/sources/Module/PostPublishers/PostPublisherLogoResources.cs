using WoW.Two.Sdk.Beta.Be.Files.Content;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.PostPublishers;

/// <summary>Loads the bundled logos of post publishers.</summary>
internal static class PostPublisherLogoResources
{
    /// <summary>Loads a publisher's bundled SVG logo.</summary>
    /// <param name="key">The publisher's key.</param>
    /// <returns>The logo's media type and bytes.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the publisher's logo resource is missing.</exception>
    public static FileContentSpec Load(string key)
    {
        using var stream = typeof(PostPublisherLogoResources).Assembly.GetManifestResourceStream($"PublisherLogos.{key}.svg")
            ?? throw new InvalidOperationException($"The logo resource for publisher '{key}' is missing.");
        var content = new byte[stream.Length];
        stream.ReadExactly(content);

        return new FileContentSpec
        {
            ContentType = PostPublisherConstants.LogoContentType,
            Content = content,
        };
    }
}
