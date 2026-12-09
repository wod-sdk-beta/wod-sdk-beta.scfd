using FluentValidation;
using FluentValidation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates what a registry declares for its post source categories: both enums' pairing with their data,
/// and the mapper.</summary>
/// <typeparam name="TExternal">The registry's external category enum.</typeparam>
/// <typeparam name="TInternal">The registry's internal category enum.</typeparam>
/// <remarks>A pass establishes that the declarations are whole and consistent, not that a route exists on the source's
/// site. The assembly scan skips the open generic, so a registry's unit test runs it on that registry.</remarks>
public sealed class PostSourceCategoriesValidator<TExternal, TInternal>
    : AbstractValidator<PostSourceCategories<TExternal, TInternal>>
    where TExternal : struct, Enum
    where TInternal : struct, Enum
{
    private const string ExternalsMember = nameof(PostSourceCategories<TExternal, TInternal>.Externals);
    private const string InternalsMember = nameof(PostSourceCategories<TExternal, TInternal>.Internals);
    private const string MapperMember = nameof(PostSourceCategories<TExternal, TInternal>.Mapper);

    private static readonly string ExternalType = typeof(TExternal).Name;
    private static readonly string InternalType = typeof(TInternal).Name;

    private static readonly Rule ExternalDeclaredOnce = new(ExternalsMember, nameof(ExternalDeclaredOnce));
    private static readonly Rule ExternalRouteRelative = new(ExternalsMember, nameof(ExternalRouteRelative));
    private static readonly Rule ExternalRouteUnique = new(ExternalsMember, nameof(ExternalRouteUnique));
    private static readonly Rule InternalDeclaredOnce = new(InternalsMember, nameof(InternalDeclaredOnce));
    private static readonly Rule InternalParentValid = new(InternalsMember, nameof(InternalParentValid));
    private static readonly Rule MapperLeafOnly = new(MapperMember, nameof(MapperLeafOnly));
    private static readonly Rule MapperExternalOnce = new(MapperMember, nameof(MapperExternalOnce));
    private static readonly Rule MapperExternalNotNested = new(MapperMember, nameof(MapperExternalNotNested));
    private static readonly Rule MapperExternalLeafCovered = new(MapperMember, nameof(MapperExternalLeafCovered));

    /// <summary>Initializes the rules for a registry's category declarations.</summary>
    public PostSourceCategoriesValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(registry => registry.Externals)
            .Custom(CheckExternalsDeclaredOnce);

        RuleFor(registry => registry.Externals)
            .Custom(CheckRoutesRelative);

        RuleFor(registry => registry.Externals)
            .Custom(CheckRoutesUnique);

        RuleFor(registry => registry.Internals)
            .Custom(CheckInternalsDeclaredOnce);

        RuleFor(registry => registry.Internals)
            .Custom(CheckParents);

        RuleFor(registry => registry.Mapper)
            .Custom(CheckParentsMapNothingAndLeavesMap);

        RuleFor(registry => registry.Mapper)
            .Custom(CheckNoExternalMappedTwice);

        RuleFor(registry => registry.Mapper)
            .Custom(CheckNoMappedExternalNested);

        RuleFor(registry => registry.Mapper)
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

    private static void CheckExternalsDeclaredOnce(
        IReadOnlyList<ExternalCategory<TExternal>> externals,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var counts = externals.GroupBy(row => row.Category).ToDictionary(group => group.Key, group => group.Count());

        foreach (var member in Members<TExternal>())
        {
            counts.TryGetValue(member, out var count);

            if (count == 0)
                Fail(context, ExternalDeclaredOnce, $"Declare external category {member} with its route.");
            else if (count > 1)
                Fail(context, ExternalDeclaredOnce, $"Declare external category {member} once, not {count} times.");
        }

        foreach (var value in counts.Keys.Where(value => !Enum.IsDefined(value)))
            Fail(context, ExternalDeclaredOnce, $"Remove the external row of {value}: no {ExternalType} member.");
    }

    private static void CheckRoutesRelative(
        IReadOnlyList<ExternalCategory<TExternal>> externals,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        foreach (var row in externals.Where(row => CategoryRoute.RelativePathOf(row.Route) is null))
        {
            Fail(
                context,
                ExternalRouteRelative,
                $"Give external category {row.Category} a relative path such as /section/, not '{row.Route}'.");
        }
    }

    private static void CheckRoutesUnique(
        IReadOnlyList<ExternalCategory<TExternal>> externals,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var shared = FirstRows(externals)
            .Select(row => (row.Category, Path: CategoryRoute.RelativePathOf(row.Route)))
            .Where(row => row.Path is not null)
            .GroupBy(row => row.Path)
            .Where(group => group.Count() > 1);

        foreach (var group in shared)
        {
            var members = Names(group.Select(row => row.Category));

            Fail(
                context,
                ExternalRouteUnique,
                $"Give external categories {members} routes that differ: all read {group.Key}.");
        }
    }

    private static void CheckInternalsDeclaredOnce(
        IReadOnlyList<InternalCategory<TInternal>> internals,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var counts = internals.GroupBy(row => row.Category).ToDictionary(group => group.Key, group => group.Count());

        foreach (var member in Members<TInternal>())
        {
            counts.TryGetValue(member, out var count);

            if (count == 0)
                Fail(context, InternalDeclaredOnce, $"Declare internal category {member} with its parent.");
            else if (count > 1)
                Fail(context, InternalDeclaredOnce, $"Declare internal category {member} once, not {count} times.");
        }

        foreach (var value in counts.Keys.Where(value => !Enum.IsDefined(value)))
            Fail(context, InternalDeclaredOnce, $"Remove the internal row of {value}: no {InternalType} member.");
    }

    private static void CheckParents(
        IReadOnlyList<InternalCategory<TInternal>> internals,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var parents = FirstRows(internals).ToDictionary(row => row.Category, row => row.Parent);

        foreach (var (category, parent) in parents)
        {
            if (parent is not { } found)
                continue;

            if (Same(found, category))
                Fail(context, InternalParentValid, $"Give internal category {category} another parent: it is its own.");
            else if (!parents.ContainsKey(found))
                Fail(context, InternalParentValid, $"Declare internal category {found}, the parent of {category}.");
        }

        foreach (var loop in LoopsOf(parents))
            Fail(context, InternalParentValid, $"Break the parent loop of {Names(loop)}: a tree has a root.");
    }

    private static void CheckParentsMapNothingAndLeavesMap(
        IPostSourceCategoryMapper<TInternal, TExternal> mapper,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var registry = context.InstanceToValidate;
        var declared = DeclaredExternals(registry).ToHashSet();

        foreach (var category in DeclaredInternals(registry))
        {
            var mapped = mapper.Map(category);
            var isParent = registry.ChildrenOf(category).Any(child => !Same(child, category));

            if (isParent && mapped.Count > 0)
                Fail(context, MapperLeafOnly, $"Map nothing for internal category {category}: it has children.");
            else if (!isParent && mapped.Count == 0)
                Fail(context, MapperLeafOnly, $"Map at least one external category for internal leaf {category}.");

            foreach (var external in mapped.Where(external => !declared.Contains(external)))
                Fail(context, MapperLeafOnly, $"Declare external category {external}, mapped by {category}.");
        }
    }

    private static void CheckNoExternalMappedTwice(
        IPostSourceCategoryMapper<TInternal, TExternal> mapper,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var twice = MappedPairs(mapper, context.InstanceToValidate)
            .GroupBy(pair => pair.External)
            .Where(group => group.Count() > 1);

        foreach (var group in twice)
        {
            var owners = Names(group.Select(pair => pair.Internal));

            Fail(context, MapperExternalOnce, $"Map external category {group.Key} once, not by {owners}.");
        }
    }

    private static void CheckNoMappedExternalNested(
        IPostSourceCategoryMapper<TInternal, TExternal> mapper,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var paths = PathsOf(context.InstanceToValidate);
        var mappedByPath = MappedPairs(mapper, context.InstanceToValidate)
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
                MapperExternalNotNested,
                $"Map external category {external} or {mappedByPath[above]}, not both: one nests under the other.");
        }
    }

    private static void CheckEveryExternalLeafCovered(
        IPostSourceCategoryMapper<TInternal, TExternal> mapper,
        ValidationContext<PostSourceCategories<TExternal, TInternal>> context)
    {
        var paths = PathsOf(context.InstanceToValidate);
        var mappedPaths = MappedPairs(mapper, context.InstanceToValidate)
            .Where(pair => paths.ContainsKey(pair.External))
            .Select(pair => paths[pair.External])
            .ToHashSet(StringComparer.Ordinal);
        var parentPaths = paths.Values.SelectMany(AncestorsOf).ToHashSet(StringComparer.Ordinal);

        foreach (var (external, path) in paths.Where(declared => !parentPaths.Contains(declared.Value)))
        {
            if (!mappedPaths.Contains(path) && !AncestorsOf(path).Any(mappedPaths.Contains))
                Fail(context, MapperExternalLeafCovered, $"Map external leaf {external}, or a category above it.");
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

    private static IEnumerable<ExternalCategory<TExternal>> FirstRows(IEnumerable<ExternalCategory<TExternal>> rows)
    {
        return rows.DistinctBy(row => row.Category);
    }

    private static IEnumerable<InternalCategory<TInternal>> FirstRows(IEnumerable<InternalCategory<TInternal>> rows)
    {
        return rows.DistinctBy(row => row.Category);
    }

    private static IEnumerable<TExternal> DeclaredExternals(PostSourceCategories<TExternal, TInternal> registry)
    {
        return registry.Externals.Select(row => row.Category).Distinct();
    }

    private static IEnumerable<TInternal> DeclaredInternals(PostSourceCategories<TExternal, TInternal> registry)
    {
        return registry.Internals.Select(row => row.Category).Distinct().Where(category => Enum.IsDefined(category));
    }

    private static List<(TInternal Internal, TExternal External)> MappedPairs(
        IPostSourceCategoryMapper<TInternal, TExternal> mapper, PostSourceCategories<TExternal, TInternal> registry)
    {
        return DeclaredInternals(registry)
            .SelectMany(category => mapper.Map(category).Select(external => (category, external)))
            .ToList();
    }

    private static Dictionary<TExternal, string> PathsOf(PostSourceCategories<TExternal, TInternal> registry)
    {
        return FirstRows(registry.Externals)
            .Where(row => Enum.IsDefined(row.Category) && CategoryRoute.RelativePathOf(row.Route) is not null)
            .ToDictionary(row => row.Category, row => CategoryRoute.RelativePathOf(row.Route)!);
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

    private static IEnumerable<List<TInternal>> LoopsOf(Dictionary<TInternal, TInternal?> parents)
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

                if (parents[node] is not { } next || !parents.ContainsKey(next) || Same(next, node))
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
