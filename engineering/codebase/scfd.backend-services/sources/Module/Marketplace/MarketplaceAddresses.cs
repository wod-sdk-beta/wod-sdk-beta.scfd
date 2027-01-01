namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Reads the addresses of a submitted listing.</summary>
internal static class MarketplaceAddresses
{
    /// <summary>Checks an absolute HTTPS address on the default port without user info.</summary>
    /// <param name="address">The address as submitted, or null.</param>
    internal static bool IsHttps(string? address)
    {
        return Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0;
    }
}
