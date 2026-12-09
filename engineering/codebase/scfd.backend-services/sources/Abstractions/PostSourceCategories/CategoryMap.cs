using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;

/// <summary>Joins a source's own tree (the external layer) to its internal tree: which internal category each external
/// node falls under, the deal each external node offers, and the routes to walk for an internal category.</summary>
/// <remarks>Only <see cref="Build"/> makes one, from a <see cref="CategoryMapSpec"/> its validator passed, so a
/// map in hand is whole: each merge, deal and exclusion names a known node, no external node is merged twice, no merge
/// touches an excluded subtree, and every external leaf is merged or excluded. The map checks none of that itself.</remarks>
public sealed class CategoryMap
{
    private readonly Dictionary<string, InternalCategorySpec> owners;
    private readonly Dictionary<string, CategoryDealType> effectiveDeals;

    private CategoryMap(
        ExternalCategoryTree external,
        CategoryTree<InternalCategorySpec> internalTree,
        Dictionary<string, InternalCategorySpec> merges,
        Dictionary<string, CategoryDealType> deals,
        IReadOnlyList<string> excluded)
    {
        External = external;
        Internal = internalTree;
        Deals = deals;
        Excluded = excluded;
        owners = new Dictionary<string, InternalCategorySpec>(StringComparer.Ordinal);
        effectiveDeals = new Dictionary<string, CategoryDealType>(StringComparer.Ordinal);

        foreach (var node in external.Nodes)
        {
            if (CategoryKey.NearestAtOrAbove(node.Key, merges.ContainsKey) is { } merged)
                owners.Add(node.Key, merges[merged]);

            if (CategoryKey.NearestAtOrAbove(node.Key, deals.ContainsKey) is { } dealt)
                effectiveDeals.Add(node.Key, deals[dealt]);
        }
    }

    /// <summary>Gets the source's own tree.</summary>
    public ExternalCategoryTree External { get; }

    /// <summary>Gets the source's internal tree.</summary>
    public CategoryTree<InternalCategorySpec> Internal { get; }

    /// <summary>Gets the deals as given, by external key; each holds for the node's whole subtree.</summary>
    public IReadOnlyDictionary<string, CategoryDealType> Deals { get; }

    /// <summary>Gets the external keys left out of every internal category, each with its whole subtree, in the order
    /// given.</summary>
    public IReadOnlyList<string> Excluded { get; }

    /// <summary>Finds the internal category an external node falls under: the one that merges the node or its nearest
    /// merged ancestor.</summary>
    /// <param name="externalKey">The external node's key.</param>
    /// <returns>The internal node; null for a node above or outside every merge.</returns>
    /// <exception cref="ArgumentException">The external tree lacks the key.</exception>
    public InternalCategorySpec? InternalOf(string externalKey)
    {
        RequireExternal(externalKey);

        return owners.GetValueOrDefault(externalKey);
    }

    /// <summary>Finds the deal an external node offers: the deal given for the node or its nearest dealt
    /// ancestor.</summary>
    /// <param name="externalKey">The external node's key.</param>
    /// <returns>The deal; null when neither the node nor an ancestor has one.</returns>
    /// <exception cref="ArgumentException">The external tree lacks the key.</exception>
    public CategoryDealType? DealOf(string externalKey)
    {
        RequireExternal(externalKey);

        return EffectiveDeal(externalKey);
    }

    /// <summary>Lists the external nodes an internal category covers: the subtrees it and its internal descendants
    /// merge.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <returns>The external nodes, in the external tree's load order.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<ExternalCategorySpec> MembersOf(string internalKey)
    {
        var covered = InternalSubtree(internalKey).Select(node => node.Key).ToHashSet(StringComparer.Ordinal);

        return External.Nodes
            .Where(node => owners.TryGetValue(node.Key, out var owner) && covered.Contains(owner.Key))
            .ToArray();
    }

    /// <summary>Lists the deals an internal category's members offer.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <returns>The distinct deals, in the order <see cref="CategoryDealType"/> declares them; empty when no member has
    /// one.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<CategoryDealType> DealsOf(string internalKey)
    {
        return MembersOf(internalKey)
            .Select(node => EffectiveDeal(node.Key))
            .OfType<CategoryDealType>()
            .Distinct()
            .Order()
            .ToArray();
    }

    /// <summary>Lists the external routes to walk for an internal category, as few as cover it.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <param name="deals">The deals to keep; none keeps every route.</param>
    /// <returns>The routes, as paths on the source's host. Each merged node gives its own route when its
    /// whole subtree offers the node's own deal; otherwise its children are walked the same way. With deals given, a
    /// route stays only when its deal is one of them.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<string> RoutesFor(string internalKey, params IReadOnlyCollection<CategoryDealType> deals)
    {
        ArgumentNullException.ThrowIfNull(deals);

        var routes = new List<string>();

        foreach (var node in InternalSubtree(internalKey))
        {
            foreach (var merge in node.Merges)
            {
                External.TryFind(merge, out var root);
                Walk(root!, deals, routes);
            }
        }

        return routes;
    }

    /// <summary>Builds the map between a source's two trees.</summary>
    /// <param name="spec">The map's spec, which must have passed its validator.</param>
    /// <param name="sourceUrl">The absolute URL of the post source the trees belong to; the external tree matches a
    /// route's host against its host.</param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentException"><paramref name="sourceUrl"/> is not an absolute URL.</exception>
    public static CategoryMap Build(CategoryMapSpec spec, Uri sourceUrl)
    {
        ArgumentNullException.ThrowIfNull(spec);

        var externalTree = ExternalCategoryTree.Load(spec.External, sourceUrl);
        var internalTree = CategoryTree<InternalCategorySpec>.Load(spec.InternalCategories);
        var merges = new Dictionary<string, InternalCategorySpec>(StringComparer.Ordinal);

        foreach (var node in internalTree.Nodes)
        {
            foreach (var key in node.Merges)
                merges.TryAdd(key, node);
        }

        var deals = spec.Deals.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        var excluded = spec.Excluded.Distinct(StringComparer.Ordinal).ToArray();

        return new CategoryMap(externalTree, internalTree, merges, deals, excluded);
    }

    private CategoryDealType? EffectiveDeal(string externalKey)
    {
        return effectiveDeals.TryGetValue(externalKey, out var deal) ? deal : null;
    }

    private void Walk(ExternalCategorySpec node, IReadOnlyCollection<CategoryDealType> filter, List<string> routes)
    {
        var deal = EffectiveDeal(node.Key);

        if (Subtree(node).All(member => EffectiveDeal(member.Key) == deal))
        {
            if (filter.Count == 0 || (deal is { } offered && filter.Contains(offered)))
                routes.Add(node.Route);

            return;
        }

        foreach (var child in External.ChildrenOf(node.Key))
            Walk(child, filter, routes);
    }

    private IEnumerable<ExternalCategorySpec> Subtree(ExternalCategorySpec node)
    {
        yield return node;

        foreach (var child in External.ChildrenOf(node.Key))
        {
            foreach (var member in Subtree(child))
                yield return member;
        }
    }

    private IEnumerable<InternalCategorySpec> InternalSubtree(string internalKey)
    {
        ArgumentNullException.ThrowIfNull(internalKey);

        if (!Internal.TryFind(internalKey, out var node))
            throw new ArgumentException($"The internal tree lacks the category '{internalKey}'.", nameof(internalKey));

        return Descend(node);

        IEnumerable<InternalCategorySpec> Descend(InternalCategorySpec parent)
        {
            yield return parent;

            foreach (var child in Internal.ChildrenOf(parent.Key))
            {
                foreach (var member in Descend(child))
                    yield return member;
            }
        }
    }

    private void RequireExternal(string externalKey)
    {
        ArgumentNullException.ThrowIfNull(externalKey);

        if (!External.TryFind(externalKey, out _))
            throw new ArgumentException($"The external tree lacks the category '{externalKey}'.", nameof(externalKey));
    }
}
