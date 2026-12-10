namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Reads the path a category route or URL names on a source's host.</summary>
/// <remarks>A route is a path on the source's host, such as <c>/nedvizhimost/kvartiry/</c>. A lookup may also give an
/// absolute URL on the host of the source's URL. The query, the fragment, a trailing <c>/</c> and a leading <c>www.</c>
/// on the host do not matter.</remarks>
public static class CategoryPaths
{
    /// <summary>Holds the root a relative route resolves against, so a route reads as the same path whichever source it is
    /// bound to.</summary>
    private static readonly Uri RouteRoot = new("http://route.invalid/");

    /// <summary>Reads the normalized path of a route or URL on a source's host.</summary>
    /// <param name="sourceUrl">The absolute URL of the post source; only its host is matched.</param>
    /// <param name="route">A relative route, or an absolute URL on the host of <paramref name="sourceUrl"/>.</param>
    /// <returns>The path, such as <c>/nedvizhimost/kvartiry</c>; null when the route is neither a path nor a URL on the
    /// source's host.</returns>
    public static string? PathOf(Uri sourceUrl, string route)
    {
        ArgumentNullException.ThrowIfNull(sourceUrl);
        ArgumentNullException.ThrowIfNull(route);

        if (AbsoluteOf(route) is { } absolute)
        {
            return string.Equals(HostOf(absolute), HostOf(sourceUrl), StringComparison.OrdinalIgnoreCase)
                ? Normalize(absolute.AbsolutePath)
                : null;
        }

        return RelativePathOf(route);
    }

    /// <summary>Reads the normalized path of a relative route, which names no host.</summary>
    /// <param name="route">A relative route, such as <c>/nedvizhimost/kvartiry/?page=2</c>.</param>
    /// <returns>The path, such as <c>/nedvizhimost/kvartiry</c>; null when the route is an absolute URL, names a
    /// host or is not a path.</returns>
    public static string? RelativePathOf(string route)
    {
        ArgumentNullException.ThrowIfNull(route);

        if (AbsoluteOf(route) is not null)
            return null;

        var end = route.IndexOfAny(['?', '#']);
        var path = end < 0 ? route : route[..end];

        return Uri.TryCreate(path, UriKind.Relative, out var relative)
            && Uri.TryCreate(RouteRoot, relative, out var resolved)
            && string.Equals(resolved.Host, RouteRoot.Host, StringComparison.Ordinal)
                ? Normalize(resolved.AbsolutePath)
                : null;
    }

    private static Uri? AbsoluteOf(string route)
    {
        return Uri.TryCreate(route, UriKind.Absolute, out var absolute)
            && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps)
                ? absolute
                : null;
    }

    private static string HostOf(Uri url)
    {
        return url.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? url.Host[4..] : url.Host;
    }

    private static string Normalize(string path)
    {
        var trimmed = path.TrimEnd('/');

        return trimmed.Length == 0 ? "/" : trimmed;
    }
}
