using FluentValidation;
using FluentValidation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates what a registry declares for its post source categories.</summary>
/// <typeparam name="TExternal">The registry's external category enum.</typeparam>
/// <typeparam name="TInternal">The registry's internal category enum.</typeparam>
/// <remarks>A pass establishes that the attributes on both enums are whole and consistent, not that a route exists on the
/// source's site. A declaration-shape error never gets here: the registry's constructor throws it. The assembly scan skips
/// the open generic, so a registry's unit test runs it on that registry.</remarks>
public sealed class PostSourceCategoriesValidator<TExternal, TInternal>
    : AbstractValidator<PostSourceCategories<TExternal, TInternal>>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    private const string RoutesMember = nameof(PostSourceCategories<TExternal, TInternal>.Routes);
    private const string ParentsMember = nameof(PostSourceCategories<TExternal, TInternal>.Parents);
    private const string MappingsMember = nameof(PostSourceCategories<TExternal, TInternal>.Mappings);

    private static readonly Rule ExternalRouteDeclared = new(RoutesMember, nameof(ExternalRouteDeclared));
    private static readonly Rule ExternalRouteRelative = new(RoutesMember, nameof(ExternalRouteRelative));
    private static readonly Rule ExternalRouteUnique = new(RoutesMember, nameof(ExternalRouteUnique));
    private static readonly Rule InternalParentValid = new(ParentsMember, nameof(InternalParentValid));
    private static readonly Rule MappingLeafOnly = new(MappingsMember, nameof(MappingLeafOnly));
    private static readonly Rule MappingExternalOnce = new(MappingsMember, nameof(MappingExternalOnce));
    private static readonly Rule MappingExternalNotNested = new(MappingsMember, nameof(MappingExternalNotNested));
    private static readonly Rule MappingExternalLeafCovered = new(MappingsMember, nameof(MappingExternalLeafCovered));

    /// <summary>Initializes the rules for a registry's category declarations.</summary>
    public PostSourceCategoriesValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(registry => registry.Routes)
            .Custom(CheckEveryExternalHasARoute);

        RuleFor(registry => registry.Routes)
            .Custom(CheckRoutesRelative);

        RuleFor(registry => registry.Routes)
            .Custom(CheckRoutesUnique);

        RuleFor(registry => registry.Parents)
            .Custom(CheckParents);

        RuleFor(registry => registry.Mappings)
            .Custom(CheckParentsMapNothingAndLeavesMap);

        RuleFor(registry => registry.Mappings)
            .Custom(CheckNoExternalMappedTwice);

        RuleFor(registry => registry.Mappings)
            .Custom(CheckNoMappedExternalNested);

        RuleFor(registry => registry.Mappings)
            .Custom(CheckEveryExternalLeafCovered);
    }

    /// <inheritdoc />
    protected override bool PreValidate(
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply the post source categories.")
        {
            ErrorCode = "NotNullValidator",
        });

        return false;
    }

    private static void CheckEveryExternalHasARoute(
        IReadOnlyDictionary<TExternal, string> routes,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        foreach (var member in Members<TExternal>().Where(member => !routes.ContainsKey(member)))
        {
            Fail(
                context,
                ExternalRouteDeclared,
                $"Give external category {member} a route: [CategoryRoute(\"/section/\")].");
        }
    }

    private static void CheckRoutesRelative(
        IReadOnlyDictionary<TExternal, string> routes,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        foreach (var (member, route) in routes.Where(row => CategoryPaths.RelativePathOf(row.Value) is null))
        {
            Fail(
                context,
                ExternalRouteRelative,
                $"Give external category {member} a relative [CategoryRoute] such as \"/section/\", not '{route}'.");
        }
    }

    private static void CheckRoutesUnique(
        IReadOnlyDictionary<TExternal, string> routes,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var shared = routes
            .Select(row => (Category: row.Key, Path: CategoryPaths.RelativePathOf(row.Value)))
            .Where(row => row.Path is not null)
            .GroupBy(row => row.Path)
            .Where(group => group.Count() > 1);

        foreach (var group in shared)
        {
            var members = Names(group.Select(row => row.Category));

            Fail(
                context,
                ExternalRouteUnique,
                $"Give external categories {members} [CategoryRoute] routes that differ: all read {group.Key}.");
        }
    }

    private static void CheckParents(
        IReadOnlyDictionary<TInternal, TInternal> parents,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        foreach (var category in parents.Where(row => Same(row.Key, row.Value)).Select(row => row.Key))
            Fail(context, InternalParentValid, $"Give {category} another [ParentCategory]: it is its own.");

        foreach (var loop in LoopsOf(parents))
            Fail(context, InternalParentValid, $"Break the [ParentCategory] loop of {Names(loop)}: a tree has a root.");
    }

    private static void CheckParentsMapNothingAndLeavesMap(
        IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> mappings,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var registry = context.InstanceToValidate;

        foreach (var category in Members<TInternal>())
        {
            var isParent = registry.ChildrenOf(category).Any(child => !Same(child, category));
            var merged = mappings.GetValueOrDefault(category);

            if (isParent && merged is not null)
                Fail(context, MappingLeafOnly, $"Remove [ExternalCategories] from {category}: it has children.");
            else if (!isParent && merged is not { Count: > 0 })
                Fail(context, MappingLeafOnly, $"Give internal leaf {category} an [ExternalCategories] of 1+ members.");
        }
    }

    private static void CheckNoExternalMappedTwice(
        IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> mappings,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var twice = MappedPairs(mappings)
            .GroupBy(pair => pair.External)
            .Where(group => group.Count() > 1);

        foreach (var group in twice)
        {
            var owners = Names(group.Select(pair => pair.Internal));

            Fail(
                context,
                MappingExternalOnce,
                $"Name external category {group.Key} in [ExternalCategories] once, not by {owners}.");
        }
    }

    private static void CheckNoMappedExternalNested(
        IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> mappings,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var paths = PathsOf(context.InstanceToValidate);
        var mappedByPath = MappedPairs(mappings)
            .Select(pair => pair.External)
            .Distinct()
            .Where(paths.ContainsKey)
            .GroupBy(external => paths[external])
            .ToDictionary(group => group.Key, group => group.First());

        foreach (var (path, external) in mappedByPath)
        {
            if (AncestorsOf(path).FirstOrDefault(mappedByPath.ContainsKey) is not { } above)
                continue;

            Fail(
                context,
                MappingExternalNotNested,
                $"Name {external} or {mappedByPath[above]} in [ExternalCategories], not both: one nests in the other.");
        }
    }

    private static void CheckEveryExternalLeafCovered(
        IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> mappings,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var paths = PathsOf(context.InstanceToValidate);
        var mappedPaths = MappedPairs(mappings)
            .Where(pair => paths.ContainsKey(pair.External))
            .Select(pair => paths[pair.External])
            .ToHashSet(StringComparer.Ordinal);
        var parentPaths = paths.Values.SelectMany(AncestorsOf).ToHashSet(StringComparer.Ordinal);

        foreach (var (external, path) in paths.Where(declared => !parentPaths.Contains(declared.Value)))
        {
            if (!mappedPaths.Contains(path) && !AncestorsOf(path).Any(mappedPaths.Contains))
            {
                Fail(
                    context,
                    MappingExternalLeafCovered,
                    $"Name external leaf {external}, or a category above it, in an [ExternalCategories].");
            }
        }
    }

    private static void Fail(
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context, Rule rule, string message)
    {
        context.AddFailure(new ValidationFailure(rule.Member, message) { ErrorCode = rule.Code });
    }

    private static IEnumerable<TEnum> Members<TEnum>()
        where TEnum : struct, Enum
    {
        return Enum.GetValues<TEnum>().Distinct();
    }

    private static List<(TInternal Internal, TExternal External)> MappedPairs(
        IReadOnlyDictionary<TInternal, IReadOnlyList<TExternal>> mappings)
    {
        return mappings
            .SelectMany(row => row.Value.Select(external => (row.Key, external)))
            .ToList();
    }

    private static Dictionary<TExternal, string> PathsOf(PostSourceCategories<TExternal, TInternal> registry)
    {
        return registry.Routes
            .Where(row => CategoryPaths.RelativePathOf(row.Value) is not null)
            .ToDictionary(row => row.Key, row => CategoryPaths.RelativePathOf(row.Value)!);
    }

    private static IEnumerable<string> AncestorsOf(string path)
    {
        while (path != "/")
        {
            var cut = path.LastIndexOf('/');
            path = cut <= 0 ? "/" : path[..cut];

            yield return path;
        }
    }

    private static IEnumerable<List<TInternal>> LoopsOf(IReadOnlyDictionary<TInternal, TInternal> parents)
    {
        var walked = new HashSet<TInternal>();

        foreach (var start in parents.Keys)
        {
            var path = new List<TInternal>();
            var node = start;

            while (true)
            {
                if (!walked.Add(node))
                {
                    if (path.IndexOf(node) is var at and >= 0)
                        yield return path[at..];

                    break;
                }

                path.Add(node);

                if (!parents.TryGetValue(node, out var next) || Same(next, node))
                    break;

                node = next;
            }
        }
    }

    private static bool Same<TEnum>(TEnum left, TEnum right)
        where TEnum : struct, Enum
    {
        return EqualityComparer<TEnum>.Default.Equals(left, right);
    }

    private static string Names<T>(IEnumerable<T> members)
    {
        return string.Join(", ", members);
    }

    private readonly record struct Rule(string Member, string Code);
}
