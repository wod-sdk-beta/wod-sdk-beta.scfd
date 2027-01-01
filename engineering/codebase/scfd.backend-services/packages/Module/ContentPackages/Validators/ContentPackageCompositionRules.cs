using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;

using Package = (ContentPackageDeclaration Declaration, string Label, ContentPublisherSpec[] Publishers,
    ContentSourceSpec[] Sources, ContentSourceCategoryBinding[] Bindings);
using Finding = (int Position, FieldError Error);

/// <summary>Checks the registered package declarations as one composition before any sync step runs.</summary>
/// <remarks>Add no spec, logo, URL or enum-route check here. Described in <c>content-packages.md</c>.</remarks>
internal static class ContentPackageCompositionRules
{
    /// <summary>Checks that each declaration owns its publisher, sources and bindings without overlap.</summary>
    /// <param name="declarations">The registered declarations; one instance listed twice counts once.</param>
    /// <returns>Each broken rule in declaration order, or <see langword="null"/> when the set is valid.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="declarations"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">A declaration is <see langword="null"/>.</exception>
    public static ValidationError? Validate(IReadOnlyList<ContentPackageDeclaration> declarations)
    {
        ArgumentNullException.ThrowIfNull(declarations);

        var packages = DistinctPackages(declarations);
        Finding[] findings =
        [
            .. MissingEntries(packages),
            .. PublisherCounts(packages),
            .. ForeignPublishers(packages),
            .. ForeignSources(packages),
            .. DuplicatePublisherKeys(packages),
            .. DuplicateSourceKeys(packages),
            .. EnumBindings(packages),
            .. CategorySets(packages),
        ];
        FieldError[] errors = [.. findings.OrderBy(finding => finding.Position).Select(finding => finding.Error)];

        return errors.Length == 0 ? null : ValidationError.From(errors);
    }

    private static Package[] DistinctPackages(IReadOnlyList<ContentPackageDeclaration> declarations)
    {
        HashSet<ContentPackageDeclaration> seen = new(ReferenceEqualityComparer.Instance);
        List<Package> packages = [];
        for (var index = 0; index < declarations.Count; index++)
        {
            if (declarations[index] is not { } declaration)
                throw new ArgumentException("Supply every package declaration.", nameof(declarations));
            if (!seen.Add(declaration))
                continue;

            var publishers = declaration.ContentPublishers.OfType<ContentPublisherSpec>().ToArray();
            var label = publishers.Length == 0
                ? $"declaration {index}"
                : $"declaration {index} ({string.Join(", ", publishers.Select(spec => spec.Key.Value))})";
            packages.Add((declaration, label, publishers, [.. declaration.ContentSources.OfType<ContentSourceSpec>()],
                [.. (declaration.CategoryBindings ?? []).OfType<ContentSourceCategoryBinding>()]));
        }

        return [.. packages];
    }

    // The other rules read each list without its nulls; the sync itself would dereference them.
    private static IEnumerable<Finding> MissingEntries(Package[] packages)
    {
        for (var position = 0; position < packages.Length; position++)
        {
            var (declaration, label, _, _, _) = packages[position];
            (string Collection, IEnumerable<object?> Entries)[] lists =
            [
                (nameof(ContentPackageDeclaration.ContentPublishers), declaration.ContentPublishers),
                (nameof(ContentPackageDeclaration.ContentSources), declaration.ContentSources),
                (nameof(ContentPackageDeclaration.CategoryBindings), declaration.CategoryBindings ?? []),
            ];
            foreach (var (collection, entries) in lists)
                if (entries.Any(entry => entry is null))
                    yield return (position, Error("MissingItem", collection,
                        $"Supply every entry of {collection} in {label}; it holds a null one."));
        }
    }

    private static IEnumerable<Finding> PublisherCounts(Package[] packages)
    {
        for (var position = 0; position < packages.Length; position++)
        {
            var (_, label, publishers, _, _) = packages[position];
            if (publishers.Length == 0)
                yield return (position, Error("MissingPublisher", nameof(ContentPackageDeclaration.ContentPublishers),
                    $"Declare one content publisher in {label}; it declares none."));
            else if (publishers.Length > 1)
                yield return (position, Error("MultiplePublishers", nameof(ContentPackageDeclaration.ContentPublishers),
                    $"Declare one content publisher in {label}, not {publishers.Length}."));
        }
    }

    private static IEnumerable<Finding> ForeignPublishers(Package[] packages)
    {
        var owners = OwnerLabels(packages, package => package.Publishers.Select(spec => spec.Key));
        for (var position = 0; position < packages.Length; position++)
        {
            var (_, label, publishers, sources, _) = packages[position];
            var declared = publishers.Select(spec => spec.Key).ToHashSet();
            foreach (var source in sources.Where(spec => !declared.Contains(spec.ContentPublisherKey)))
                yield return (position, Error("ForeignPublisher", nameof(ContentSourceSpec.ContentPublisherKey),
                    $"Content source {source.Key.Value} names publisher {source.ContentPublisherKey.Value},"
                    + $" which {label} does not declare. Name a publisher the same package declares."
                    + DeclaredBy(owners, source.ContentPublisherKey)));
        }
    }

    private static IEnumerable<Finding> ForeignSources(Package[] packages)
    {
        var owners = OwnerLabels(packages, package => package.Sources.Select(spec => spec.Key));
        for (var position = 0; position < packages.Length; position++)
        {
            var (_, label, _, sources, bindings) = packages[position];
            var declared = sources.Select(spec => spec.Key).ToHashSet();
            foreach (var binding in bindings.Where(item => !declared.Contains(item.ContentSourceKey)))
                yield return (position, Error("ForeignSource", nameof(ContentSourceCategoryBinding.ContentSourceKey),
                    $"The binding of {TypeName(binding.ExternalCategoryType)} names content source {binding.ContentSourceKey.Value},"
                    + $" which {label} does not declare. Bind a source the same package declares."
                    + DeclaredBy(owners, binding.ContentSourceKey)));
        }
    }

    private static IEnumerable<Finding> DuplicatePublisherKeys(Package[] packages)
    {
        return packages.SelectMany((package, position) =>
                package.Publishers.Select(spec => spec.Key).Distinct().Select(key => (Key: key, Position: position)))
            .GroupBy(claim => claim.Key).Where(group => group.Count() > 1)
            .Select(group => (group.First().Position, Error("DuplicatePublisherKey", nameof(ContentPublisherSpec.Key),
                $"Publisher key {group.Key.Value} is claimed by"
                + $" {string.Join(" and ", group.Select(claim => packages[claim.Position].Label))}."
                + " Give each package its own publisher key.")));
    }

    private static IEnumerable<Finding> DuplicateSourceKeys(Package[] packages)
    {
        return packages
            .SelectMany((package, position) => package.Sources.Select(spec => (spec.Key, Position: position)))
            .GroupBy(declared => declared.Key).Where(group => group.Count() > 1)
            .Select(group => (group.First().Position, Error("DuplicateSourceKey", nameof(ContentSourceSpec.Key),
                $"Content source key {group.Key.Value} is declared {group.Count()} times,"
                + $" by {string.Join(" and ", group.Select(declared => packages[declared.Position].Label).Distinct())}."
                + " Declare each source key once.")));
    }

    private static IEnumerable<Finding> EnumBindings(Package[] packages)
    {
        // One identical binding repeated for the same source and enum is harmless, so it counts once.
        var pairs = packages.SelectMany((package, position) => package.Bindings
                .Where(binding => binding.ExternalCategoryType is not null)
                .Select(binding => (Source: binding.ContentSourceKey, Enum: binding.ExternalCategoryType, Position: position)))
            .DistinctBy(pair => (pair.Source, pair.Enum)).ToArray();

        return
        [
            .. pairs.GroupBy(pair => pair.Source).Where(group => group.Count() > 1)
                .Select(group => (group.First().Position,
                    Error("MultipleSourceEnums", nameof(ContentSourceCategoryBinding.ExternalCategoryType),
                        $"Content source {group.Key.Value} binds {group.Count()} category enums:"
                        + $" {string.Join(", ", group.Select(pair => TypeName(pair.Enum)))}. Bind one enum to each source."))),
            .. pairs.GroupBy(pair => pair.Enum).Where(group => group.Count() > 1)
                .Select(group => (group.First().Position,
                    Error("SharedEnum", nameof(ContentSourceCategoryBinding.ContentSourceKey),
                        $"Category enum {TypeName(group.Key)} is bound to {group.Count()} content sources:"
                        + $" {string.Join(", ", group.Select(pair => pair.Source.Value))}. Bind each enum to one source."))),
        ];
    }

    // Two sets of one enum claim each category twice, so the code is the one a range answers for that.
    private static IEnumerable<Finding> CategorySets(Package[] packages)
    {
        return packages.SelectMany((package, position) => package.Bindings
                .Where(binding => binding.ExternalCategoryType is not null)
                .Select(binding => (Source: binding.ContentSourceKey, Enum: binding.ExternalCategoryType, SetKey: binding.CategorySetKey, Position: position)))
            .DistinctBy(bound => (bound.Source, bound.Enum, bound.SetKey))
            .GroupBy(bound => (bound.Source, bound.Enum)).Where(group => group.Count() > 1)
            .Select(group => (group.First().Position, Error("DuplicateKey", nameof(ContentSourceCategoryBinding.CategorySetKey),
                $"Content source {group.Key.Source.Value} binds category enum {TypeName(group.Key.Enum)} under {group.Count()} set keys:"
                + $" {string.Join(", ", group.Select(bound => bound.SetKey))}. Give the source one set key.")));
    }

    private static Dictionary<TKey, string> OwnerLabels<TKey>(
        Package[] packages,
        Func<Package, IEnumerable<TKey>> keysOf) where TKey : notnull
    {
        Dictionary<TKey, string> owners = [];
        foreach (var package in packages)
            foreach (var key in keysOf(package))
                owners.TryAdd(key, package.Label);

        return owners;
    }

    private static string DeclaredBy<TKey>(Dictionary<TKey, string> owners, TKey key) where TKey : notnull
    {
        return owners.TryGetValue(key, out var label) ? $" {label} declares it." : string.Empty;
    }

    private static string TypeName(Type? type)
    {
        return type?.FullName ?? type?.Name ?? "nothing";
    }

    private static FieldError Error(
        string code,
        string property,
        string message)
    {
        return new() { Property = property, Code = code, Message = message };
    }
}
