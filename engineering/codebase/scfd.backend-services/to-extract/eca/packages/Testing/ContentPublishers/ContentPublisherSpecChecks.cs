using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentPublishers;

/// <summary>Checks the content publisher specifications a package declares against the content publisher rules.</summary>
/// <remarks>Described in <c>to-extract/eca/packages/Testing/README.md</c>.</remarks>
public static class ContentPublisherSpecChecks
{
    /// <summary>Checks every declared specification.</summary>
    /// <param name="specs">The package's declared specifications.</param>
    /// <returns>One failure per broken member, each led by its specification's key.</returns>
    public static IReadOnlyList<string> SpecsValid(IEnumerable<ContentPublisherSpec> specs)
    {
        ArgumentNullException.ThrowIfNull(specs);

        ContentPublisherSpec[] all = [.. specs];

        return
        [
            .. all.SelectMany(spec => SpecValid(spec).Select(failure => $"{spec?.Key.Value}: {failure}")),
            .. all.OfType<ContentPublisherSpec>().GroupBy(spec => spec.Key.Value, StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => $"{group.Key}: Key: Declare publisher key {group.Key} once, not {group.Count()} times."),
        ];
    }

    /// <summary>Checks one declared specification.</summary>
    /// <param name="spec">The declared specification.</param>
    /// <returns>One failure per broken member, led by the member's name; empty when the specification passes.</returns>
    public static IReadOnlyList<string> SpecValid(ContentPublisherSpec spec)
    {
        if (spec is null)
            return ["Supply a publisher specification."];

        var logo = spec.Logo;
        string?[] failures =
        [
            Failure(nameof(ContentPublisherSpec.Key), StringKeys.IsValid<OrganizationKey>(spec.Key.Value) ? null : "Supply the organization key in lowercase snake_case."),
            Failure(nameof(ContentPublisherSpec.Name), TextChecks.FailureOf(spec.Name, "publisher name", ContentPublisherConstants.MaxNameLength)),
            Failure(nameof(ContentPublisherSpec.Description), TextChecks.FailureOf(spec.Description, "publisher description", ContentPublisherConstants.MaxDescriptionLength)),
            Failure(nameof(ContentPublisherSpec.Logo), logo is null ? "Supply the publisher logo." : null),
            // TODO: the logo rules, and an SVG parse, belong to WoD.Sdk.Beta.Be.Files.Testing (backlog: publisher logo checks).
            Failure("Logo.Content", logo is not null && logo.Content.Length is < 1 or > ContentPublisherConstants.MaxLogoSizeBytes
                ? $"Supply between 1 and {ContentPublisherConstants.MaxLogoSizeBytes} bytes for the publisher logo." : null),
            Failure("Logo.ContentType", logo is not null && !string.Equals(logo.ContentType, ContentPublisherConstants.LogoContentType, StringComparison.Ordinal)
                ? $"Supply the publisher logo as {ContentPublisherConstants.LogoContentType}, not '{logo.ContentType}'." : null),
        ];

        return [.. failures.OfType<string>()];
    }

    private static string? Failure(string member, string? message) => message is null ? null : $"{member}: {message}";

}
