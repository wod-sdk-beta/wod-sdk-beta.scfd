namespace WoD.Sdk.Beta.Be.Ore.Testing.Urls;

/// <summary>Checks a declared address: an absolute http or https URL in its canonical form, safe to store.</summary>
/// <remarks>Described in <c>packages/Testing/README.md</c>.</remarks>
public static class UrlChecks
{
    /// <summary>Checks a declared address.</summary>
    /// <param name="url">The address.</param>
    /// <param name="subject">What the address is, for the message, such as <c>content source URL</c>.</param>
    /// <param name="maxLength">The most characters its absolute form may hold.</param>
    /// <param name="requireDnsHost">Whether the host must be a DNS name, as a web address's is.</param>
    /// <returns>The first failure; null when the address passes.</returns>
    public static string? FailureOf(
        Uri? url,
        string subject,
        int maxLength,
        bool requireDnsHost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        if (url is null)
            return $"Supply the {subject}.";
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            return $"Supply the {subject} as an absolute http or https address.";
        if (url.UserInfo.Length > 0)
            return $"Supply the {subject} without user information: credentials never belong in a stored address.";
        if (requireDnsHost && url.HostNameType != UriHostNameType.Dns)
            return $"Supply the {subject} by its DNS host name, not an IP address or another host form.";
        if (url.AbsoluteUri.Contains('#', StringComparison.Ordinal))
            return $"Supply the {subject} without a fragment.";
        if (!string.Equals(url.OriginalString, url.AbsoluteUri, StringComparison.Ordinal))
            return $"Supply the {subject} exactly as its absolute form: a lowercase scheme and host, a root path, no default port and no unescaped character.";

        return url.AbsoluteUri.Length > maxLength ? $"Supply the {subject} within {maxLength} characters." : null;
    }
}
