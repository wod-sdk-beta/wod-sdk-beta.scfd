namespace WoD.Sdk.Beta.Be.Scfd.Registration;

/// <summary>Reads a tenant slug as it is stored.</summary>
internal static class TenantSlug
{
    /// <summary>Returns the slug trimmed and in lower case.</summary>
    /// <param name="slug">The slug as sent.</param>
    internal static string Normalize(string? slug)
    {
        return slug?.Trim().ToLowerInvariant() ?? string.Empty;
    }
}
