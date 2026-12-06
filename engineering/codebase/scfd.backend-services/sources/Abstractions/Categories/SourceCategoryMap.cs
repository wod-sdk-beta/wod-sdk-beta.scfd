namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

/// <summary>Joins a source's own tree (the external layer) to its internal tree: which internal category each external
/// node falls under, the deal each external node offers, and the routes to walk for an internal category.</summary>
/// <remarks>Only <see cref="Build"/> makes one, so every map in hand is whole: each merge, deal and exclusion names a
/// known node, no external node is merged or dealt twice, no merge touches an excluded subtree, and every external leaf
/// is merged or excluded.</remarks>
public sealed class SourceCategoryMap
{
    private readonly Dictionary<string, InternalCategoryNode> owners;
    private readonly Dictionary<string, SourceDeal> effectiveDeals;

    private SourceCategoryMap(
        SourceCategoryTree external,
        CategoryTree<InternalCategoryNode> internalTree,
        Dictionary<string, InternalCategoryNode> merges,
        Dictionary<string, SourceDeal> deals,
        IReadOnlyList<string> excluded)
    {
        External = external;
        Internal = internalTree;
        Deals = deals;
        Excluded = excluded;
        owners = new Dictionary<string, InternalCategoryNode>(StringComparer.Ordinal);
        effectiveDeals = new Dictionary<string, SourceDeal>(StringComparer.Ordinal);

        foreach (var node in external.Nodes)
        {
            if (NearestKey(node.Key, merges.ContainsKey) is { } merged)
                owners.Add(node.Key, merges[merged]);

            if (NearestKey(node.Key, deals.ContainsKey) is { } dealt)
                effectiveDeals.Add(node.Key, deals[dealt]);
        }
    }

    /// <summary>Gets the source's own tree.</summary>
    public SourceCategoryTree External { get; }

    /// <summary>Gets the source's internal tree.</summary>
    public CategoryTree<InternalCategoryNode> Internal { get; }

    /// <summary>Gets the deals as given, by external key; each holds for the node's whole subtree.</summary>
    public IReadOnlyDictionary<string, SourceDeal> Deals { get; }

    /// <summary>Gets the external keys left out of every internal category, each with its whole subtree, in the order
    /// given.</summary>
    public IReadOnlyList<string> Excluded { get; }

    /// <summary>Finds the internal category an external node falls under: the one that merges the node or its nearest
    /// merged ancestor.</summary>
    /// <param name="externalKey">The external node's key.</param>
    /// <returns>The internal node; null for a node above or outside every merge.</returns>
    /// <exception cref="ArgumentException">The external tree lacks the key.</exception>
    public InternalCategoryNode? InternalOf(string externalKey)
    {
        RequireExternal(externalKey);

        return owners.GetValueOrDefault(externalKey);
    }

    /// <summary>Finds the deal an external node offers: the deal given for the node or its nearest dealt
    /// ancestor.</summary>
    /// <param name="externalKey">The external node's key.</param>
    /// <returns>The deal; null when neither the node nor an ancestor has one.</returns>
    /// <exception cref="ArgumentException">The external tree lacks the key.</exception>
    public SourceDeal? DealOf(string externalKey)
    {
        RequireExternal(externalKey);

        return EffectiveDeal(externalKey);
    }

    /// <summary>Lists the external nodes an internal category covers: the subtrees it and its internal descendants
    /// merge.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <returns>The external nodes, in the external tree's load order.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<SourceCategoryNode> MembersOf(string internalKey)
    {
        var covered = InternalSubtree(internalKey).Select(node => node.Key).ToHashSet(StringComparer.Ordinal);

        return External.Nodes
            .Where(node => owners.TryGetValue(node.Key, out var owner) && covered.Contains(owner.Key))
            .ToArray();
    }

    /// <summary>Lists the deals an internal category's members offer.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <returns>The distinct deals, in the order <see cref="SourceDeal"/> declares them; empty when no member has
    /// one.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<SourceDeal> DealsOf(string internalKey)
    {
        return MembersOf(internalKey)
            .Select(node => EffectiveDeal(node.Key))
            .OfType<SourceDeal>()
            .Distinct()
            .Order()
            .ToArray();
    }

    /// <summary>Lists the external routes to walk for an internal category, as few as cover it.</summary>
    /// <param name="internalKey">The internal node's key.</param>
    /// <param name="deals">The deals to keep; none keeps every route.</param>
    /// <returns>The routes, relative to the external tree's base URL. Each merged node gives its own route when its
    /// whole subtree offers the node's own deal; otherwise its children are walked the same way. With deals given, a
    /// route stays only when its deal is one of them.</returns>
    /// <exception cref="ArgumentException">The internal tree lacks the key.</exception>
    public IReadOnlyList<string> RoutesFor(string internalKey, params IReadOnlyCollection<SourceDeal> deals)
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

    /// <summary>Builds the map between a source's two trees, after checking that it covers the external tree
    /// once.</summary>
    /// <param name="externalTree">The source's own tree.</param>
    /// <param name="internalTree">The source's internal tree, whose nodes name their merges.</param>
    /// <param name="deals">The deal per external key; each holds for the node's whole subtree.</param>
    /// <param name="excluded">The external keys left out of every internal category, each with its whole
    /// subtree.</param>
    /// <returns>The map.</returns>
    /// <exception cref="ArgumentException">A merge, a deal or an exclusion names a key the external tree lacks; a merge
    /// is the same as or sits under another merge; a deal is the same as or sits under another deal; a merge sits at or
    /// under an excluded node, or an excluded node sits under a merge; or an external leaf is neither merged nor
    /// excluded.</exception>
    public static SourceCategoryMap Build(
        SourceCategoryTree externalTree,
        CategoryTree<InternalCategoryNode> internalTree,
        IEnumerable<KeyValuePair<string, SourceDeal>> deals,
        IEnumerable<string> excluded)
    {
        ArgumentNullException.ThrowIfNull(externalTree);
        ArgumentNullException.ThrowIfNull(internalTree);
        ArgumentNullException.ThrowIfNull(deals);
        ArgumentNullException.ThrowIfNull(excluded);

        var merges = MergesByKey(externalTree, internalTree);
        var dealt = DealsByKey(externalTree, deals);
        var left = new List<string>();
        var leftKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in excluded)
        {
            if (key is null || !externalTree.TryFind(key, out _))
                throw new ArgumentException($"The exclusion '{key}' names a category the external tree lacks.", nameof(excluded));

            if (leftKeys.Add(key))
                left.Add(key);
        }

        foreach (var (key, owner) in merges)
        {
            if (NearestKey(key, leftKeys.Contains) is { } exclusion)
            {
                throw new ArgumentException(
                    $"The merge '{key}' of '{owner.Key}' sits at or under the excluded category '{exclusion}'.",
                    nameof(excluded));
            }
        }

        foreach (var key in left)
        {
            if (CategoryKey.ParentOf(key) is { } parent && NearestKey(parent, merges.ContainsKey) is { } merge)
            {
                throw new ArgumentException(
                    $"The excluded category '{key}' sits under the merge '{merge}' of '{merges[merge].Key}'.",
                    nameof(excluded));
            }
        }

        var uncovered = externalTree.Nodes.FirstOrDefault(node => externalTree.ChildrenOf(node.Key).Count == 0
            && NearestKey(node.Key, key => merges.ContainsKey(key) || leftKeys.Contains(key)) is null);

        if (uncovered is not null)
        {
            throw new ArgumentException(
                $"The external leaf '{uncovered.Key}' is neither merged nor excluded.", nameof(internalTree));
        }

        return new SourceCategoryMap(externalTree, internalTree, merges, dealt, left);
    }

    private static Dictionary<string, InternalCategoryNode> MergesByKey(
        SourceCategoryTree externalTree, CategoryTree<InternalCategoryNode> internalTree)
    {
        var merges = new Dictionary<string, InternalCategoryNode>(StringComparer.Ordinal);

        foreach (var node in internalTree.Nodes)
        {
            foreach (var key in node.Merges)
            {
                if (key is null || !externalTree.TryFind(key, out _))
                {
                    throw new ArgumentException(
                        $"The internal category '{node.Key}' merges '{key}', which the external tree lacks.",
                        nameof(internalTree));
                }

                if (merges.TryGetValue(key, out var other))
                {
                    throw new ArgumentException(
                        $"The external category '{key}' is merged twice, by '{other.Key}' and '{node.Key}'.",
                        nameof(internalTree));
                }

                merges.Add(key, node);
            }
        }

        foreach (var (key, owner) in merges)
        {
            if (CategoryKey.ParentOf(key) is { } parent && NearestKey(parent, merges.ContainsKey) is { } above)
            {
                throw new ArgumentException(
                    $"The merge '{key}' of '{owner.Key}' sits under the merge '{above}' of '{merges[above].Key}'.",
                    nameof(internalTree));
            }
        }

        return merges;
    }

    private static Dictionary<string, SourceDeal> DealsByKey(
        SourceCategoryTree externalTree, IEnumerable<KeyValuePair<string, SourceDeal>> deals)
    {
        var dealt = new Dictionary<string, SourceDeal>(StringComparer.Ordinal);

        foreach (var (key, deal) in deals)
        {
            if (key is null || !externalTree.TryFind(key, out _))
                throw new ArgumentException($"The deal of '{key}' names a category the external tree lacks.", nameof(deals));

            if (!Enum.IsDefined(deal))
                throw new ArgumentException($"The deal of '{key}' is not a defined value.", nameof(deals));

            if (!dealt.TryAdd(key, deal))
                throw new ArgumentException($"The external category '{key}' has a deal twice.", nameof(deals));
        }

        foreach (var key in dealt.Keys)
        {
            if (CategoryKey.ParentOf(key) is { } parent && NearestKey(parent, dealt.ContainsKey) is { } above)
            {
                throw new ArgumentException(
                    $"The deal of '{key}' sits under the deal of '{above}'.", nameof(deals));
            }
        }

        return dealt;
    }

    private static string? NearestKey(string key, Func<string, bool> has)
    {
        for (string? current = key; current is not null; current = CategoryKey.ParentOf(current))
        {
            if (has(current))
                return current;
        }

        return null;
    }

    private SourceDeal? EffectiveDeal(string externalKey)
    {
        return effectiveDeals.TryGetValue(externalKey, out var deal) ? deal : null;
    }

    private void Walk(SourceCategoryNode node, IReadOnlyCollection<SourceDeal> filter, List<string> routes)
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

    private IEnumerable<SourceCategoryNode> Subtree(SourceCategoryNode node)
    {
        yield return node;

        foreach (var child in External.ChildrenOf(node.Key))
        {
            foreach (var member in Subtree(child))
                yield return member;
        }
    }

    private IEnumerable<InternalCategoryNode> InternalSubtree(string internalKey)
    {
        ArgumentNullException.ThrowIfNull(internalKey);

        if (!Internal.TryFind(internalKey, out var node))
            throw new ArgumentException($"The internal tree lacks the category '{internalKey}'.", nameof(internalKey));

        return Descend(node);

        IEnumerable<InternalCategoryNode> Descend(InternalCategoryNode parent)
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
