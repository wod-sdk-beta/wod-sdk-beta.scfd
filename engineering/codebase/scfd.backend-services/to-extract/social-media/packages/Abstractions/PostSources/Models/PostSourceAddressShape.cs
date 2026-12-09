using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Models;

/// <summary>Holds the exact shape of a platform's post source address: what surrounds its handle and the pattern the handle matches.</summary>
/// <param name="Prefix">What precedes the handle, the scheme and host included.</param>
/// <param name="Suffix">What follows the handle.</param>
/// <param name="HandleName">What the handle is called in a message.</param>
/// <param name="HandlePattern">The pattern the handle matches.</param>
public sealed record PostSourceAddressShape(string Prefix, string Suffix, string HandleName, Regex HandlePattern)
{
    /// <summary>Describes the shape: the address with a placeholder for its handle, and the pattern the handle matches.</summary>
    /// <returns>The description, such as <c>https://x.com/{handle} where the handle matches ^[a-z0-9_]{1,15}$</c>.</returns>
    public string Describe() => $"{Prefix}{{{HandleName}}}{Suffix} where the {HandleName} matches {HandlePattern}";

    /// <summary>Tells whether an address is exactly this shape: the prefix, a handle the pattern accepts, and the suffix.</summary>
    /// <param name="url">The address, read as its absolute form.</param>
    /// <returns><see langword="true"/> when the address is exactly the shape; <see langword="false"/> for any other address, a query, a fragment or another segment included.</returns>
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
