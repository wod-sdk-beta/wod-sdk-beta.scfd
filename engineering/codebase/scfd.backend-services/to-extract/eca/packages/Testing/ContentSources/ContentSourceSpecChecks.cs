using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;

/// <summary>Checks the content source specifications a package declares against the content source rules.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public static class ContentSourceSpecChecks
{
    /// <summary>Checks every declared specification.</summary>
    /// <param name="specs">The package's declared specifications.</param>
    /// <returns>One failure per broken member, each led by its specification's key.</returns>
    public static IReadOnlyList<string> SpecsValid(IEnumerable<ContentSourceSpec> specs)
    {
        ArgumentNullException.ThrowIfNull(specs);

        return [.. specs.SelectMany(spec => SpecValid(spec).Select(failure => $"{spec?.Key.Value}: {failure}"))];
    }

    /// <summary>Checks one declared specification.</summary>
    /// <param name="spec">The declared specification.</param>
    /// <returns>One failure per broken member, led by the member's name; empty when the specification passes.</returns>
    public static IReadOnlyList<string> SpecValid(ContentSourceSpec spec)
    {
        if (spec is null)
            return ["Supply a content source specification."];

        string?[] failures =
        [
            Failure(nameof(ContentSourceSpec.Key), StringKeys.IsValid<ContentSourceKey>(spec.Key.Value) ? null : "Supply the content source key in lowercase snake_case."),
            Failure(nameof(ContentSourceSpec.ContentPublisherKey), StringKeys.IsValid<OrganizationKey>(spec.ContentPublisherKey.Value) ? null : "Supply the organization key in lowercase snake_case."),
            Failure(nameof(ContentSourceSpec.Name), TextFailure(spec.Name, "content source name", ContentSourceConstants.MaxNameLength)),
            Failure(nameof(ContentSourceSpec.PlatformInstanceType), Enum.IsDefined(spec.PlatformInstanceType) ? null : $"Supply a defined platform, not {spec.PlatformInstanceType}."),
            Failure(nameof(ContentSourceSpec.Url), UrlFailure(spec)),
            Failure(nameof(ContentSourceSpec.ReadMethod), ReadMethodFailure(spec)),
        ];

        return [.. failures.OfType<string>()];
    }

    private static string? Failure(string member, string? message) => message is null ? null : $"{member}: {message}";

    private static string? TextFailure(string? value, string subject, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return $"Supply the {subject}.";
        if (value.Length > maxLength)
            return $"Supply the {subject} within {maxLength} characters.";

        return value.AsSpan().Trim().Length == value.Length ? null : $"Supply the {subject} without leading or trailing whitespace.";
    }

    private static string? UrlFailure(ContentSourceSpec spec)
    {
        var url = spec.Url;
        var platform = spec.PlatformInstanceType;

        if (url is null)
            return "Supply the content source URL.";
        if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
            return "Supply the content source URL as an absolute http or https address.";
        if (url.UserInfo.Length > 0)
            return "Supply the content source URL without user information: credentials never belong in a stored address.";
        if (platform == PlatformInstanceType.Other && url.HostNameType is UriHostNameType.IPv4 or UriHostNameType.IPv6)
            return "Supply a web content source URL by its DNS host name, not an IP address.";
        if (url.AbsoluteUri.Contains('#', StringComparison.Ordinal))
            return "Supply the content source URL without a fragment.";
        if (!string.Equals(url.OriginalString, url.AbsoluteUri, StringComparison.Ordinal))
            return "Supply the content source URL exactly as its absolute form: a lowercase scheme and host, a root path, no default port and no unescaped character.";
        if (url.AbsoluteUri.Length > ContentSourceConstants.MaxUrlLength)
            return $"Supply the content source URL within {ContentSourceConstants.MaxUrlLength} characters.";

        return PlatformAddressShapes.ByInstanceType.TryGetValue(platform, out var shape) && !shape.Matches(url)
            ? $"Supply a {platform} content source as {shape.Describe()}, with no query, fragment or other segment."
            : null;
    }

    private static string? ReadMethodFailure(ContentSourceSpec spec)
    {
        if (!Enum.IsDefined(spec.ReadMethod))
            return $"Supply a defined read method, not {spec.ReadMethod}.";
        if (!Enum.IsDefined(spec.PlatformInstanceType))
            return null;

        var allowed = PlatformReadMethods.Of(spec.PlatformInstanceType);

        return allowed.Contains(spec.ReadMethod)
            ? null
            : $"Supply a read method a {spec.PlatformInstanceType} content source allows: {string.Join(", ", allowed.Order())}.";
    }
}
