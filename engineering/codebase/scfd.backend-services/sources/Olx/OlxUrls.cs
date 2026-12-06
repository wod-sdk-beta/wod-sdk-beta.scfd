using System.Globalization;
using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Restricts OLX navigation to public routes and preserves the exact saved search across pagination.</summary>
public static partial class OlxUrls
{
    /// <summary>Answers whether a host is OLX Uzbekistan's, <c>olx.uz</c> or <c>www.olx.uz</c>, ignoring case.</summary>
    /// <param name="host">The host name, with no scheme, port or path.</param>
    /// <returns>True for an OLX Uzbekistan host.</returns>
    public static bool IsHost(string host)
    {
        return host.Equals("olx.uz", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.olx.uz", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsPublic(Uri uri)
    {
        return uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo.Length == 0 && IsHost(uri.IdnHost)
            && (AdKey(uri) is not null || CatalogPath().IsMatch(uri.AbsolutePath));
    }

    internal static string? AdKey(Uri uri)
    {
        if (uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length > 0 || !IsHost(uri.IdnHost)) return null;

        Match match = AdPath().Match(uri.AbsolutePath);
        return match.Success ? match.Groups["id"].Value : null;
    }

    internal static Uri? Resolve(Uri basis, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || !Uri.TryCreate(basis, raw, out Uri? uri) || !IsPublic(uri)) return null;

        return new UriBuilder(uri) { Fragment = string.Empty }.Uri;
    }

    internal static string DetailUrl(Uri uri)
    {
        return new UriBuilder(uri) { Query = string.Empty, Fragment = string.Empty }.Uri.AbsoluteUri;
    }

    internal static string? RealEstateCategoryPath(Uri basis, string raw)
    {
        Uri? category = Resolve(basis, raw);
        return category is not null && RealEstatePath().IsMatch(category.AbsolutePath)
            ? category.AbsolutePath.TrimEnd('/') : null;
    }

    internal static Uri? NextPage(Uri current, string? raw)
    {
        Uri? next = Resolve(current, raw);

        if (next is null || AdKey(next) is not null || next.IdnHost != current.IdnHost
            || next.AbsolutePath != current.AbsolutePath) return null;

        List<KeyValuePair<string, string>> before = Parameters(current.Query);
        List<KeyValuePair<string, string>> after = Parameters(next.Query);

        if (!IsPage(after, out int nextPage) || !IsPage(before, out int currentPage) || nextPage <= currentPage) return null;

        var sourceFilters = before.Where(pair => pair.Key != "page" && !IsTracking(pair.Key)).ToList();
        foreach (IGrouping<string, KeyValuePair<string, string>> group in after.Where(pair => pair.Key != "page" && !IsTracking(pair.Key)).GroupBy(pair => pair.Key))
        {
            if (!group.Select(pair => pair.Value).Order(StringComparer.Ordinal)
                .SequenceEqual(sourceFilters.Where(pair => pair.Key == group.Key).Select(pair => pair.Value).Order(StringComparer.Ordinal)))
                return null;
        }
        string query = string.Join('&', sourceFilters.Append(new("page", nextPage.ToString(CultureInfo.InvariantCulture)))
            .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
        return new UriBuilder(current) { Query = query, Fragment = string.Empty }.Uri;
    }

    private static bool IsPage(IReadOnlyList<KeyValuePair<string, string>> values, out int page)
    {
        string[] pages = values.Where(pair => pair.Key == "page").Select(pair => pair.Value).ToArray();
        page = 1;
        return pages.Length == 0 || pages.Length == 1
            && int.TryParse(pages[0], NumberStyles.None, CultureInfo.InvariantCulture, out page) && page is >= 1 and <= 10000;
    }

    private static List<KeyValuePair<string, string>> Parameters(string query)
    {
        return query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(part => part.Split('=', 2))
            .Select(parts => new KeyValuePair<string, string>(Decode(parts[0]), parts.Length > 1 ? Decode(parts[1]) : string.Empty)).ToList();
    }

    private static string Decode(string value)
    {
        return Uri.UnescapeDataString(value.Replace('+', ' '));
    }

    private static bool IsTracking(string key)
    {
        return key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase) || key is "reason" or "fbclid" or "gclid";
    }

    [GeneratedRegex(@"^/(?:oz/|ru/)?d/(?:oz/|ru/)?(?:obyavlenie|elon)/[^/]*-ID(?<id>[a-zA-Z0-9]+)\.html$", RegexOptions.CultureInvariant)]
    private static partial Regex AdPath();

    [GeneratedRegex(@"^/(?:oz/|ru/)?(?:$|(?:nedvizhimost|transport|elektronika|rabota|uslugi|dom-i-sad|detskiy-mir|moda-i-stil|hobbi-otdyh-i-sport|zhivotnye|otdam-darom|obmen-barter|biznes-i-uslugi|list|obyavleniya)(?:/.*)?$|q-[^/]+/?$)", RegexOptions.CultureInvariant)]
    private static partial Regex CatalogPath();

    [GeneratedRegex(@"^/(?:oz/|ru/)?nedvizhimost(?:/|$)", RegexOptions.CultureInvariant)]
    private static partial Regex RealEstatePath();
}
