using System.Text.RegularExpressions;
using FluentValidation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Extensions;

/// <summary>Extends FluentValidation rule builders with the category key and category tree checks.</summary>
public static class CategoryTreeRuleExtensions
{
    /// <summary>Requires the text to be a category key: lowercase English kebab-case segments separated by <c>/</c>,
    /// no deeper than <see cref="CategoryConstants.MaxDepth"/>.</summary>
    /// <param name="rule">The rule builder of the category key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    /// <remarks>The rule stops at its first failure only under a validator that sets
    /// <see cref="AbstractValidator{T}.RuleLevelCascadeMode"/> to <see cref="CascadeMode.Stop"/>.</remarks>
    public static IRuleBuilderOptions<T, string> MustBeCategoryKey<T>(this IRuleBuilder<T, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .NotEmpty()
            .Matches(CategoryConstants.KeyPattern)
            .WithMessage("Supply the category key as lowercase English kebab-case segments separated by '/'.")
            .Must(key => CategoryKey.DepthOf(key) <= CategoryConstants.MaxDepth)
            .WithMessage($"Keep the category key within {CategoryConstants.MaxDepth} levels.");
    }

    /// <summary>Requires the nodes to form one tree: no key repeats and every node's parent is in the tree.</summary>
    /// <param name="rule">The rule builder of the node list member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TNode">The node type.</typeparam>
    /// <returns>The rule builder, for chaining.</returns>
    /// <remarks>A node whose key lacks the key form is left to <see cref="MustBeCategoryKey{T}"/> on the node, and a
    /// failure names the category by its key.</remarks>
    public static IRuleBuilder<T, IReadOnlyList<TNode>> MustFormACategoryTree<T, TNode>(
        this IRuleBuilder<T, IReadOnlyList<TNode>> rule)
        where TNode : class, ICategoryNode
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.Custom((nodes, context) =>
        {
            foreach (var failure in TreeFailures(nodes))
                context.AddFailure(failure);
        });
    }

    private static IEnumerable<string> TreeFailures<TNode>(IReadOnlyList<TNode>? nodes)
        where TNode : class, ICategoryNode
    {
        if (nodes is null)
            yield break;

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var formed = new List<string>();

        foreach (var node in nodes)
        {
            if (node?.Key is not { } key || !Regex.IsMatch(key, CategoryConstants.KeyPattern, RegexOptions.CultureInvariant))
                continue;

            if (keys.Add(key))
                formed.Add(key);
            else
                yield return $"The category key '{key}' repeats.";
        }

        foreach (var key in formed)
        {
            if (CategoryKey.ParentOf(key) is { } parent && !keys.Contains(parent))
                yield return $"The category '{key}' names the parent '{parent}', which the tree lacks.";
        }
    }
}
