using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Platforms.Addresses.Models;

/// <summary>Holds the exact shape of an address on a platform: its affixes and handle pattern.</summary>
/// <param name="Prefix">What precedes the handle, the scheme and host included.</param>
/// <param name="Suffix">What follows the handle.</param>
/// <param name="HandleName">What the handle is called in a message.</param>
/// <param name="HandlePattern">The pattern the handle matches.</param>
public sealed record PlatformAddressShape(
    string Prefix,
    string Suffix,
    string HandleName,
    Regex HandlePattern)
{
    /// <summary>Describes the shape: the address with a handle placeholder, and the handle pattern.</summary>
    /// <returns>The text, such as <c>https://x.com/{handle} where the handle matches ^[a-z0-9_]{1,15}$</c>.</returns>
    public string Describe()
    {
        return $"{Prefix}{{{HandleName}}}{Suffix} where the {HandleName} matches {HandlePattern}";
    }

    /// <summary>Tells whether an address is exactly this shape: prefix, an accepted handle and suffix.</summary>
    /// <param name="url">The address, read as its absolute form.</param>
    /// <returns><see langword="true"/> when the address is exactly the shape, else <see langword="false"/>.</returns>
    public bool Matches(Uri url)
    {
        ArgumentNullException.ThrowIfNull(url);

        var address = url.AbsoluteUri;

        return address.Length > Prefix.Length + Suffix.Length
            && address.StartsWith(Prefix, StringComparison.Ordinal)
            && address.EndsWith(Suffix, StringComparison.Ordinal)
            && HandlePattern.IsMatch(address[Prefix.Length..^Suffix.Length]);
    }
}
