using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Logos;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPublishers;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Omd.Testing.Brands;
using WoD.Sdk.Beta.Be.Omd.Testing.Organizations;

namespace WoD.Sdk.Beta.Be.Eca.Testing.ContentPackages;

/// <summary>Checks the declarations of the packages a consumer registers, as one set.</summary>
/// <remarks>Described in <c>packages/Testing/README.md</c>.</remarks>
public static class ContentPackageChecks
{
    /// <summary>Runs every check over the set.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>Every failure, each led by its specification's key; empty when the set passes.</returns>
    public static IReadOnlyList<string> Valid(IEnumerable<ContentPackageDeclaration> declarations)
    {
        var all = Declared.Of(declarations);

        return [.. SpecsValid(all), .. KeysUnique(all), .. SourceAddressesUnique(all), .. ReferencesResolve(all), .. LogosValid(all),
            .. CategoryBindingsResolve(all), .. CategoryBindingsUnique(all), .. CategoryRoutesDeclared(all)];
    }

    /// <summary>Checks every organization, brand, publisher and source specification.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>One failure per broken member, each led by its specification's key.</returns>
    public static IReadOnlyList<string> SpecsValid(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return SpecsValid(Declared.Of(declarations));
    }

    /// <summary>Checks that no organization, brand, publisher or source key is declared twice.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>One failure per repeated key, each led by the key.</returns>
    public static IReadOnlyList<string> KeysUnique(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return KeysUnique(Declared.Of(declarations));
    }

    /// <summary>Checks that no two sources read the same platform and URL.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>One failure per shared address, led by the first source's key.</returns>
    public static IReadOnlyList<string> SourceAddressesUnique(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return SourceAddressesUnique(Declared.Of(declarations));
    }

    /// <summary>Checks that every source has its publisher and every publisher and brand its organization.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>One failure per unresolved key, each led by the referring specification's key.</returns>
    public static IReadOnlyList<string> ReferencesResolve(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return ReferencesResolve(Declared.Of(declarations));
    }

    /// <summary>Checks that every brand and publisher logo is a well-formed SVG that runs no script.</summary>
    /// <param name="declarations">The registered packages' declarations.</param>
    /// <returns>One failure per bad logo, each led by its specification's key.</returns>
    public static IReadOnlyList<string> LogosValid(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return LogosValid(Declared.Of(declarations));
    }

    /// <summary>Checks that each category binding names a declared content source.</summary>
    /// <param name="declarations">The package declarations to check together.</param>
    /// <returns>One message per binding whose source no package declares.</returns>
    public static IReadOnlyList<string> CategoryBindingsResolve(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return CategoryBindingsResolve(Declared.Of(declarations));
    }

    /// <summary>Checks that a source binds at most one enum under one set key, and an enum belongs to one source.</summary>
    /// <param name="declarations">The package declarations to check together.</param>
    /// <returns>One message per source with several enums or set keys and per enum with several sources.</returns>
    public static IReadOnlyList<string> CategoryBindingsUnique(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return CategoryBindingsUnique(Declared.Of(declarations));
    }

    /// <summary>Checks that each binding names an enum and that every member of it carries a route.</summary>
    /// <param name="declarations">The package declarations to check together.</param>
    /// <returns>One message per binding that is no enum and per member without a route.</returns>
    public static IReadOnlyList<string> CategoryRoutesDeclared(IEnumerable<ContentPackageDeclaration> declarations)
    {
        return CategoryRoutesDeclared(Declared.Of(declarations));
    }

    private static IReadOnlyList<string> SpecsValid(Declared all)
    {
        return
        [
            .. all.Organizations.SelectMany(spec => Led(spec?.Key.Value, OrganizationSpecChecks.SpecValid(spec!))),
            .. all.Brands.SelectMany(spec => Led(spec?.Key, BrandSpecChecks.SpecValid(spec!))),
            .. all.ContentPublishers.SelectMany(
                spec => Led(spec?.Key.Value, ContentPublisherSpecChecks.SpecValid(spec!))),
            .. all.ContentSources.SelectMany(spec => Led(spec?.Key.Value, ContentSourceSpecChecks.SpecValid(spec!))),
        ];
    }

    private static IReadOnlyList<string> KeysUnique(Declared all)
    {
        return
        [
            .. Repeated("organization", all.Organizations.OfType<OrganizationSpec>().Select(spec => spec.Key.Value)),
            .. Repeated("brand", all.Brands.OfType<BrandSpec>().Select(spec => spec.Key)),
            .. Repeated("content publisher", all.ContentPublishers.OfType<ContentPublisherSpec>().Select(spec => spec.Key.Value)),
            .. Repeated(
                "content source",
                all.ContentSources.OfType<ContentSourceSpec>().Select(spec => spec.Key.Value)),
        ];
    }

    private static IReadOnlyList<string> SourceAddressesUnique(Declared all)
    {
        return
        [
            .. all.ContentSources.OfType<ContentSourceSpec>().Where(spec => spec.Url is { IsAbsoluteUri: true })
                .GroupBy(spec => (spec.PlatformInstanceType, spec.Url.AbsoluteUri)).Where(group => group.Count() > 1)
                .Select(group => $"{group.First().Key.Value}: Url: Give content sources {string.Join(", ", group.Select(spec => spec.Key.Value))} addresses that differ: all read {group.Key.PlatformInstanceType} {group.Key.AbsoluteUri}."),
        ];
    }

    private static IReadOnlyList<string> ReferencesResolve(Declared all)
    {
        var organizations = all.Organizations.OfType<OrganizationSpec>().Select(spec => spec.Key.Value).ToHashSet(StringComparer.Ordinal);
        var publishers = all.ContentPublishers.OfType<ContentPublisherSpec>().Select(spec => spec.Key.Value).ToHashSet(StringComparer.Ordinal);

        return
        [
            .. all.ContentSources.OfType<ContentSourceSpec>().Where(spec => !publishers.Contains(spec.ContentPublisherKey.Value))
                .Select(spec => $"{spec.Key.Value}: {nameof(ContentSourceSpec.ContentPublisherKey)}: Declare content publisher {spec.ContentPublisherKey.Value} for the source."),
            .. all.ContentPublishers.OfType<ContentPublisherSpec>().Where(spec => !organizations.Contains(spec.Key.Value))
                .Select(spec => $"{spec.Key.Value}: {nameof(ContentPublisherSpec.Key)}: Declare organization {spec.Key.Value} for the publisher."),
            .. all.Brands.OfType<BrandSpec>().Where(spec => !organizations.Contains(spec.OrganizationKey.Value))
                .Select(spec => $"{spec.Key}: {nameof(BrandSpec.OrganizationKey)}: Declare organization {spec.OrganizationKey.Value} for the brand."),
        ];
    }

    private static IReadOnlyList<string> LogosValid(Declared all)
    {
        return
        [
            .. all.Brands.OfType<BrandSpec>().Select(spec => (spec.Key, Failure: LogoChecks.FailureOf(spec.Logo)))
                .Where(item => item.Failure is not null).Select(item => $"{item.Key}: {nameof(BrandSpec.Logo)}: {item.Failure}"),
            .. all.ContentPublishers.OfType<ContentPublisherSpec>().Select(spec => (Key: spec.Key.Value, Failure: LogoChecks.FailureOf(spec.Logo)))
                .Where(item => item.Failure is not null).Select(item => $"{item.Key}: {nameof(ContentPublisherSpec.Logo)}: {item.Failure}"),
        ];
    }

    private static IReadOnlyList<string> CategoryBindingsResolve(Declared all)
    {
        var sources = all.ContentSources.OfType<ContentSourceSpec>().Select(spec => spec.Key.Value).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. all.CategoryBindings.OfType<ContentSourceCategoryBinding>().Where(binding => !sources.Contains(binding.ContentSourceKey.Value))
                .Select(binding => $"{binding.ContentSourceKey.Value}: {nameof(ContentSourceCategoryBinding.ContentSourceKey)}: Declare content source {binding.ContentSourceKey.Value} for the category binding."),
        ];
    }

    private static IReadOnlyList<string> CategoryBindingsUnique(Declared all)
    {
        // One identical binding repeated for the same source and enum is harmless, so it counts once.
        var declared = all.CategoryBindings.OfType<ContentSourceCategoryBinding>().Where(binding => binding.ExternalCategoryType is not null)
            .DistinctBy(binding => (binding.ContentSourceKey.Value, binding.ExternalCategoryType, binding.CategorySetKey)).ToArray();
        var bindings = declared.DistinctBy(binding => (binding.ContentSourceKey.Value, binding.ExternalCategoryType)).ToArray();
        return
        [
            .. bindings.GroupBy(binding => binding.ContentSourceKey.Value, StringComparer.Ordinal).Where(group => group.Count() > 1)
                .Select(group => $"{group.Key}: {nameof(ContentSourceCategoryBinding.ExternalCategoryType)}: Bind one enum to content source {group.Key}, not {string.Join(", ", group.Select(binding => binding.ExternalCategoryType.FullName ?? binding.ExternalCategoryType.Name))}."),
            .. bindings.GroupBy(binding => binding.ExternalCategoryType).Where(group => group.Count() > 1)
                .Select(group => $"{group.First().ContentSourceKey.Value}: {nameof(ContentSourceCategoryBinding.ContentSourceKey)}: Bind enum {group.Key.FullName ?? group.Key.Name} to one content source, not {string.Join(", ", group.Select(binding => binding.ContentSourceKey.Value))}."),
            .. declared.GroupBy(binding => (binding.ContentSourceKey.Value, binding.ExternalCategoryType)).Where(group => group.Count() > 1)
                .Select(group => $"{group.Key.Value}: {nameof(ContentSourceCategoryBinding.CategorySetKey)}: Give content source {group.Key.Value} one category set key, not {string.Join(", ", group.Select(binding => binding.CategorySetKey))}."),
        ];
    }

    private static IReadOnlyList<string> CategoryRoutesDeclared(Declared all)
    {
        return
        [
            .. all.CategoryBindings.OfType<ContentSourceCategoryBinding>().SelectMany(binding => RouteFailures(binding)
                .Select(failure => $"{binding.ContentSourceKey.Value}: {nameof(ContentSourceCategoryBinding.ExternalCategoryType)}: {failure}")),
        ];
    }

    private static IEnumerable<string> RouteFailures(ContentSourceCategoryBinding binding)
    {
        if (binding.ExternalCategoryType is not { IsEnum: true } type)
            return [$"Bind an enum, not {binding.ExternalCategoryType?.Name ?? "nothing"}."];
        var routeOf = typeof(EnumRoutes<>).MakeGenericType(type).GetMethod(nameof(EnumRoutes<DayOfWeek>.RouteOf))!;
        return [.. Enum.GetValues(type).Cast<object>().Where(member => routeOf.Invoke(null, [member]) is not string)
            .Select(member => $"Give {type.Name}.{member} a route.")];
    }

    private static IEnumerable<string> Led(string? key, IReadOnlyList<string> failures)
    {
        return failures.Select(failure => $"{key}: {failure}");
    }

    private static IEnumerable<string> Repeated(string kind, IEnumerable<string> keys)
    {
        return keys.GroupBy(key => key, StringComparer.Ordinal).Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: Key: Declare {kind} key {group.Key} once, not {group.Count()} times.");
    }

    private sealed record Declared(
        OrganizationSpec?[] Organizations,
        BrandSpec?[] Brands,
        ContentPublisherSpec?[] ContentPublishers,
        ContentSourceSpec?[] ContentSources,
        ContentSourceCategoryBinding?[] CategoryBindings)
    {
        public static Declared Of(IEnumerable<ContentPackageDeclaration> declarations)
        {
            ArgumentNullException.ThrowIfNull(declarations);

            ContentPackageDeclaration[] all = [.. declarations];

            if (all.Any(declaration => declaration is null))
                throw new ArgumentException("Supply every package declaration.", nameof(declarations));

            return new(
                [.. all.SelectMany(declaration => declaration.Organizations)],
                [.. all.SelectMany(declaration => declaration.Brands)],
                [.. all.SelectMany(declaration => declaration.ContentPublishers)],
                [.. all.SelectMany(declaration => declaration.ContentSources)],
                [.. all.SelectMany(declaration => declaration.CategoryBindings ?? [])]);
        }
    }
}
