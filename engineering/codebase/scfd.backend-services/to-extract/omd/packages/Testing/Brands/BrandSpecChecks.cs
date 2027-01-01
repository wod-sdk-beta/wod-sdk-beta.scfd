using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Omd.Brands.Constants;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace WoD.Sdk.Beta.Be.Omd.Testing.Brands;

/// <summary>Checks the brand specifications a package declares against the brand rules.</summary>
/// <remarks>Described in <c>packages/Testing/README.md</c>.</remarks>
public static class BrandSpecChecks
{
    /// <summary>Checks one declared specification.</summary>
    /// <param name="spec">The declared specification.</param>
    /// <returns>One failure per broken member, led by the member's name; empty when the specification passes.</returns>
    public static IReadOnlyList<string> SpecValid(BrandSpec spec)
    {
        if (spec is null)
            return ["Supply a brand specification."];

        var logo = spec.Logo;
        string?[] failures =
        [
            Failure(nameof(BrandSpec.Key), IsKey(spec.Key) ? null : "Supply the brand key in lowercase snake_case."),
            Failure(nameof(BrandSpec.Name), TextChecks.FailureOf(spec.Name, "brand name", BrandConstants.MaxNameLength)),
            Failure(nameof(BrandSpec.Description), TextChecks.FailureOf(spec.Description, "brand description", BrandConstants.MaxDescriptionLength)),
            Failure(nameof(BrandSpec.OrganizationKey), StringKeys.IsValid<OrganizationKey>(spec.OrganizationKey.Value) ? null : "Supply the organization key in lowercase snake_case."),
            Failure(nameof(BrandSpec.Logo), logo is null ? "Supply the brand logo." : null),
            Failure("Logo.Content", logo is not null && logo.Content.Length is < 1 or > BrandConstants.MaxLogoSizeBytes
                ? $"Supply between 1 and {BrandConstants.MaxLogoSizeBytes} bytes for the brand logo." : null),
            Failure("Logo.ContentType", logo is not null && !string.Equals(logo.ContentType, BrandConstants.LogoContentType, StringComparison.Ordinal)
                ? $"Supply the brand logo as {BrandConstants.LogoContentType}, not '{logo.ContentType}'." : null),
        ];

        return [.. failures.OfType<string>()];
    }

    private static bool IsKey(string? key)
    {
        return key is { Length: > 0 and <= BrandConstants.MaxKeyLength } && Regex.IsMatch(key, BrandConstants.KeyPattern);
    }

    private static string? Failure(string member, string? message)
    {
        return message is null ? null : $"{member}: {message}";
    }
}
