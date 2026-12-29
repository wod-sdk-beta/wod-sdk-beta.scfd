using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Restricts discovery and canonical identity to Afisha's public source routes.</summary>
internal static partial class AfishaUrls
{
    internal const string CollectedLocale = "ru";

    internal static IReadOnlyDictionary<string, LocalizedText> Sections { get; } = new Dictionary<string, LocalizedText>(StringComparer.Ordinal)
    {
        ["fashion"] = ScfdLocalizedText.Of("Fashion", ru: "Мода", uz: "Moda"),
        ["exhibitions"] = ScfdLocalizedText.Of("Exhibitions", ru: "Выставки", uz: "Ko'rgazmalar"),
        ["concerts"] = ScfdLocalizedText.Of("Concerts", ru: "Концерты", uz: "Konsertlar"),
    };

    internal static bool IsHost(string host)
    {
        return host.Equals("afisha.uz", StringComparison.OrdinalIgnoreCase)
            || host.Equals("www.afisha.uz", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsRussianPath(Uri uri) =>
        uri.AbsolutePath == "/" + CollectedLocale
        || uri.AbsolutePath.StartsWith("/" + CollectedLocale + "/", StringComparison.Ordinal);

    internal static Uri? Resolve(Uri basis, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(basis, value.Trim(), out Uri? uri)
            || uri.Scheme is not ("http" or "https") || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo)
            || !IsHost(uri.IdnHost))
            return null;

        return new UriBuilder(uri) { Fragment = string.Empty }.Uri;
    }

    internal static bool IsArticle(Uri uri)
    {
        return IsHost(uri.IdnHost) && ArticlePath().IsMatch(uri.AbsolutePath);
    }

    internal static bool IsCategory(Uri uri) => Section(uri) is not null;

    /// <summary>Names the collected section a category listing URL belongs to, or null for any other URL.</summary>
    internal static string? Section(Uri uri)
    {
        if (!IsHost(uri.IdnHost))
            return null;

        Match match = CategoryPath().Match(uri.AbsolutePath);
        return match.Success && Sections.ContainsKey(match.Groups[1].Value) ? match.Groups[1].Value : null;
    }

    /// <summary>Names the picture an address shows and ranks its size; Afisha's unsized original ranks highest.</summary>
    /// <remarks>Any address but a sized one of Afisha's media is a picture of its own (<c>afisha.md</c>).</remarks>
    internal static (string Key, int SizeRank) Picture(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || !IsHost(uri.IdnHost)
            || MediaPath().Match(uri.AbsolutePath) is not { Success: true } match)
            return (url, 0);

        int rank = match.Groups["size"].Value switch { "s" => 1, "m" => 2, "l" => 3, _ => 4 };

        return (match.Groups["name"].Value + match.Groups["type"].Value, rank);
    }

    internal static string Identity(Uri url)
    {
        return new UriBuilder(url)
        {
            Host = "www.afisha.uz", Scheme = "https", Port = -1, Query = string.Empty, Fragment = string.Empty,
        }.Uri.AbsoluteUri.TrimEnd('/');
    }

    [GeneratedRegex(@"^/(?:ru|uz)/(?:[a-z0-9-]+/)?20\d{2}/\d{2}/\d{2}/[^/]+/?$", RegexOptions.CultureInvariant)]
    private static partial Regex ArticlePath();

    [GeneratedRegex(@"^/(?:ru|uz)/([a-z0-9-]+)/?$", RegexOptions.CultureInvariant)]
    private static partial Regex CategoryPath();

    [GeneratedRegex(@"^(?<name>/uploads/media/\d{4}/\d{2}/[0-9a-f]{32})(?:_(?<size>[sml]))?(?<type>\.(?:webp|jpe?g|png))$",
        RegexOptions.CultureInvariant)]
    private static partial Regex MediaPath();
}
