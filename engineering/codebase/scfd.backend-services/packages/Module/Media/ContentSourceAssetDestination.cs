using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Restricts copies to the source's host and declared image domains, or to its platform's signed hosts.</summary>
/// <param name="host">The source's own host.</param>
/// <param name="signedHosts">The host endings the source's platform signs media on; with any, no other host counts.</param>
/// <param name="domains">The image domains the source's adapter declares.</param>
internal sealed class ContentSourceAssetDestination(
    string host,
    IReadOnlyList<string> signedHosts,
    IReadOnlyList<string>? domains = null)
    : IFetchDestinationPolicy
{
    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return destination.Scheme == Uri.UriSchemeHttps
            && destination.IsDefaultPort && destination.UserInfo.Length == 0
            && (signedHosts.Count > 0
                ? !destination.Query.Contains("access_token", StringComparison.OrdinalIgnoreCase)
                    && signedHosts.Any(
                        suffix => destination.IdnHost.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                : string.Equals(destination.IdnHost, host, StringComparison.OrdinalIgnoreCase) || IsOnDeclaredDomain(destination.IdnHost));
    }

    /// <summary>Tells whether a host is a declared domain or a subdomain of one.</summary>
    private bool IsOnDeclaredDomain(string candidate)
    {
        return domains?.Any(domain =>
            string.Equals(candidate, domain, StringComparison.OrdinalIgnoreCase)
            || candidate.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)) == true;
    }
}
