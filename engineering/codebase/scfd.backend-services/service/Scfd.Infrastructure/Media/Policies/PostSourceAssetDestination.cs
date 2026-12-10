using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;

namespace Scfd.Infrastructure.Media.Policies;

/// <summary>Restricts web copies to the source host and declared image domains, Instagram ones to Meta CDNs.</summary>
internal sealed class PostSourceAssetDestination(string host, bool isInstagram, IReadOnlyList<string>? domains = null) : IFetchDestinationPolicy
{
    /// <inheritdoc />
    public bool IsAllowed(Uri destination) => destination.Scheme == Uri.UriSchemeHttps
        && destination.IsDefaultPort && destination.UserInfo.Length == 0
        && (isInstagram
            ? !destination.Query.Contains("access_token", StringComparison.OrdinalIgnoreCase)
                && (destination.IdnHost.EndsWith(InstagramConstants.CdnHostSuffix, StringComparison.OrdinalIgnoreCase)
                    || destination.IdnHost.EndsWith(InstagramConstants.FacebookCdnHostSuffix, StringComparison.OrdinalIgnoreCase))
            : string.Equals(destination.IdnHost, host, StringComparison.OrdinalIgnoreCase) || IsOnDeclaredDomain(destination.IdnHost));

    /// <summary>Tells whether a host is a declared domain or a subdomain of one.</summary>
    private bool IsOnDeclaredDomain(string candidate) => domains?.Any(domain =>
        string.Equals(candidate, domain, StringComparison.OrdinalIgnoreCase)
        || candidate.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)) == true;
}
