using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Ore.Testing.Urls;
using WoD.Sdk.Beta.Be.Testing.Texts;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;

/// <summary>Checks the content source specifications a package declares against the content source rules.</summary>
/// <remarks>Described in <c>packages/Testing/README.md</c>.</remarks>
public static class ContentSourceSpecChecks
{
    /// <summary>Checks every declared specification.</summary>
    /// <param name="specs">The package's declared specifications.</param>
    /// <returns>One failure per broken member, each led by its specification's key.</returns>
    public static IReadOnlyList<string> SpecsValid(IEnumerable<ContentSourceSpec> specs)
    {
        ArgumentNullException.ThrowIfNull(specs);

        ContentSourceSpec[] all = [.. specs];
        ContentSourceSpec[] declared = [.. all.OfType<ContentSourceSpec>()];

        return
        [
            .. all.SelectMany(spec => SpecValid(spec).Select(failure => $"{spec?.Key.Value}: {failure}")),
            .. declared.GroupBy(spec => spec.Key.Value, StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => $"{group.Key}: Key: Declare content source key {group.Key} once, not {group.Count()} times."),
            .. declared.Where(spec => spec.Url is { IsAbsoluteUri: true }).GroupBy(spec => (spec.PlatformInstanceType, spec.Url.AbsoluteUri)).Where(group => group.Count() > 1)
                .Select(group => $"{group.First().Key.Value}: Url: Give content sources {string.Join(", ", group.Select(spec => spec.Key.Value))} addresses that differ: all read {group.Key.PlatformInstanceType} {group.Key.AbsoluteUri}."),
        ];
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
            Failure(nameof(ContentSourceSpec.Name), TextChecks.FailureOf(spec.Name, "content source name", ContentSourceConstants.MaxNameLength)),
            Failure(nameof(ContentSourceSpec.PlatformInstanceType), Enum.IsDefined(spec.PlatformInstanceType) ? null : $"Supply a defined platform, not {spec.PlatformInstanceType}."),
            Failure(nameof(ContentSourceSpec.Url), UrlFailure(spec)),
            Failure(nameof(ContentSourceSpec.ReadMethod), ReadMethodFailure(spec)),
        ];

        return [.. failures.OfType<string>()];
    }

    private static string? Failure(string member, string? message)
    {
        return message is null ? null : $"{member}: {message}";
    }

    private static string? UrlFailure(ContentSourceSpec spec)
    {
        var url = spec.Url;
        var platform = spec.PlatformInstanceType;

        if (UrlChecks.FailureOf(url, "content source URL", ContentSourceConstants.MaxUrlLength, requireDnsHost: platform == PlatformInstanceType.Other) is { } failure)
            return failure;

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
