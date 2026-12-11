namespace WoD.Sdk.Beta.Be.Ore.Urls;

/// <summary>Reads the parts of an http address: its absolute form, its host and a normalized path.</summary>
public static class UrlParts
{
    /// <summary>Reads a text as an absolute http or https address.</summary>
    /// <param name="text">The text, such as a route or a URL.</param>
    /// <returns>The address; null when the text is not an absolute http or https URL.</returns>
    public static Uri? AbsoluteOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return Uri.TryCreate(text, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps)
                ? absolute
                : null;
    }

    /// <summary>Reads the host of an address, without a leading <c>www.</c> label.</summary>
    /// <param name="url">The address.</param>
    /// <returns>The host, such as <c>olx.uz</c> for <c>https://www.olx.uz/</c>.</returns>
    public static string HostOf(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        return url.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? url.Host[4..] : url.Host;
    }

    /// <summary>Normalizes a path: drops its trailing slashes.</summary>
    /// <param name="path">The path, such as <c>/nedvizhimost/kvartiry/</c>.</param>
    /// <returns>The path without trailing slashes; <c>/</c> for the root.</returns>
    public static string Normalize(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var trimmed = path.TrimEnd('/');

        return trimmed.Length == 0 ? "/" : trimmed;
    }
}
