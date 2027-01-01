using System.Diagnostics.CodeAnalysis;
using WoD.Sdk.Beta.Be.Http.Safety;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds where a fetch may go: public web addresses, and redirects that stay within their host.</summary>
internal static class DestinationRules
{
    internal static bool IsWebUri([NotNullWhen(true)] Uri? uri)
    {
        return uri is { IsAbsoluteUri: true }
            && uri.UserInfo.Length == 0 && uri.Scheme is "http" or "https";
    }

    /// <summary>Tells whether a redirect keeps its host and never leaves HTTPS.</summary>
    internal static bool IsSafeRedirect(Uri from, [NotNullWhen(true)] Uri? to)
    {
        return IsWebUri(to)
            && string.Equals(from.IdnHost.TrimEnd('.'), to.IdnHost.TrimEnd('.'), StringComparison.OrdinalIgnoreCase)
            && (from.Scheme != Uri.UriSchemeHttps || to.Scheme == Uri.UriSchemeHttps);
    }

    /// <summary>Tells whether a reply sends the fetch on; a redirect that carries a challenge is an answer.</summary>
    internal static bool ShouldFollowRedirect(HttpResponseMessage response)
    {
        return (int)response.StatusCode is 301 or 302 or 303 or 307 or 308
            && !GenericChallengeDetector.HasCloudflareChallenge(response.AllHeaders());
    }

    /// <summary>Gets the address a redirect names, safe or not; null when it names none that can be read.</summary>
    internal static Uri? RedirectTarget(Uri from, HttpResponseMessage response)
    {
        return response.Headers.Location is { } location && Uri.TryCreate(from, location, out var resolved)
            ? resolved
            : null;
    }

    /// <summary>Tells whether the outbound guard stopped the request, which says nothing about the host.</summary>
    internal static bool IsBlocked(Exception error)
    {
        for (Exception? cause = error; cause is not null; cause = cause.InnerException)
            if (cause is OutboundAddressBlockedException)
                return true;

        return false;
    }
}
