using System.Globalization;
using System.Text;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Reads what a scope states: its canonical key, its stored form and whether two are the same.</summary>
internal static class PipelineScopes
{
    /// <summary>Holds the parameter name the scope key writes the URL under.</summary>
    internal const string UrlName = "url";

    /// <summary>Returns the canonical scope key; <c>*</c> stands for the whole source.</summary>
    /// <param name="scope">The scope, or null for the whole source.</param>
    /// <returns>The key, or null when the scope is not a valid one.</returns>
    internal static string? KeyOf(PipelineScope? scope)
    {
        var url = scope?.Url?.Trim();
        var parameters = scope?.Parameters ?? new Dictionary<string, string>();

        if (scope?.IsRestrictedToPath == true && string.IsNullOrEmpty(url))
            return null;
        if (string.IsNullOrEmpty(url) && parameters.Count == 0)
            return PipelineConstants.WholeScopeKey;

        var parts = new List<string>();
        if (!string.IsNullOrEmpty(url))
        {
            if (NormalizeUrl(url) is not { } normalizedUrl)
                return null;

            parts.Add(UrlName + "=" + Uri.EscapeDataString(normalizedUrl));
        }

        foreach (var (name, value) in parameters.OrderBy(pair => pair.Key.Trim(), StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            parts.Add(Uri.EscapeDataString(name.Trim()) + "=" + Uri.EscapeDataString(value?.Trim() ?? string.Empty));
        }

        return (scope?.IsRestrictedToPath == true ? "path:" : string.Empty) + string.Join('&', parts);
    }

    /// <summary>Returns a valid scope as it is stored, its parameters trimmed.</summary>
    internal static PipelineScope Normalize(PipelineScope scope)
    {
        return scope with
        {
            Parameters = (scope.Parameters ?? new Dictionary<string, string>())
                .ToDictionary(
                    pair => pair.Key.Trim(),
                    pair => pair.Value?.Trim() ?? string.Empty,
                    StringComparer.Ordinal),
        };
    }

    /// <summary>Whether two scopes state the same URL, restriction and parameters, trimmed.</summary>
    internal static bool IsSame(PipelineScope stored, PipelineScope stated)
    {
        static IEnumerable<(string, string)> Parameters(PipelineScope scope)
        {
            return (scope.Parameters ?? new Dictionary<string, string>())
                .Select(pair => (Name: pair.Key.Trim(), Value: pair.Value?.Trim() ?? string.Empty))
                .OrderBy(pair => pair.Name, StringComparer.Ordinal).ThenBy(pair => pair.Value, StringComparer.Ordinal);
        }

        return (stored.Url?.Trim() ?? string.Empty) == (stated.Url?.Trim() ?? string.Empty)
            && stored.IsRestrictedToPath == stated.IsRestrictedToPath
            && Parameters(stored).SequenceEqual(Parameters(stated));
    }

    /// <summary>Returns an http(s) URL with a lowercase host, a sorted query and no default port or fragment.</summary>
    internal static string? NormalizeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        var query = uri.Query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .OrderBy(pair => pair, StringComparer.Ordinal);
        var builder = new StringBuilder()
            .Append(uri.Scheme).Append("://").Append(uri.IdnHost.ToLowerInvariant());
        if (!uri.IsDefaultPort)
            builder.Append(':').Append(uri.Port.ToString(CultureInfo.InvariantCulture));
        builder.Append(uri.AbsolutePath);
        var sortedQuery = string.Join('&', query);
        if (sortedQuery.Length > 0)
            builder.Append('?').Append(sortedQuery);

        return builder.ToString();
    }
}
