using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates a post source's internal tree specification and its map onto the source's own tree.</summary>
/// <remarks>
/// A passing spec may build a <see cref="CategoryMap"/>, which checks none of this data again.
///
/// Nested validators, outer to inner:
///
/// | Member | Validator |
/// |---|---|
/// | <see cref="CategoryMapSpec.External"/> | <see cref="ExternalCategoryTreeSpecValidator"/> |
/// | <see cref="CategoryMapSpec.InternalCategories"/> | <see cref="InternalCategorySpecValidator"/> |
///
/// Extending <see cref="CategoryMapSpec"/> requires updating this validator.
/// </remarks>
public sealed class CategoryMapSpecValidator : AbstractValidator<CategoryMapSpec>
{
    /// <summary>Initializes the rules for category map specifications.</summary>
    public CategoryMapSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.External)
            .NotNull()
            .SetValidator(new ExternalCategoryTreeSpecValidator());

        RuleFor(spec => spec.InternalCategories)
            .NotNull();

        RuleForEach(spec => spec.InternalCategories)
            .NotNull()
            .SetValidator(new InternalCategorySpecValidator());

        RuleFor(spec => spec.InternalCategories)
            .MustFormACategoryTree();

        RuleFor(spec => spec.Deals)
            .NotNull();

        RuleForEach(spec => spec.Deals)
            .ChildRules(deal => deal.RuleFor(pair => pair.Value).IsInEnum());

        RuleFor(spec => spec.Excluded)
            .NotNull();

        RuleFor(spec => spec)
            .Custom(ReportMapFailures);
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<CategoryMapSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category map specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }

    private static void ReportMapFailures(CategoryMapSpec spec, ValidationContext<CategoryMapSpec> context)
    {
        if (spec.External?.Categories is not { } externalCategories)
            return;

        var externalKeys = externalCategories
            .Select(category => category?.Key)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var external = externalKeys.ToHashSet(StringComparer.Ordinal);
        var merges = MergesByKey(spec, external, context);
        var left = ExcludedKeys(spec, external, context);

        ReportDeals(spec, external, context);

        foreach (var (key, owner) in merges)
        {
            if (CategoryKey.NearestAtOrAbove(key, left.Contains) is { } exclusion)
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.Excluded),
                    $"The merge '{key}' of '{owner.Key}' sits at or under the excluded category '{exclusion}'.");
            }
        }

        foreach (var key in left)
        {
            if (CategoryKey.ParentOf(key) is { } parent && CategoryKey.NearestAtOrAbove(parent, merges.ContainsKey) is { } merge)
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.Excluded),
                    $"The excluded category '{key}' sits under the merge '{merge}' of '{merges[merge].Key}'.");
            }
        }

        var parents = externalKeys.Select(CategoryKey.ParentOf).OfType<string>().ToHashSet(StringComparer.Ordinal);

        foreach (var leaf in externalKeys.Where(key => !parents.Contains(key)))
        {
            if (CategoryKey.NearestAtOrAbove(leaf, key => merges.ContainsKey(key) || left.Contains(key)) is null)
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.InternalCategories),
                    $"The external leaf '{leaf}' is neither merged nor excluded.");
            }
        }
    }

    private static Dictionary<string, InternalCategorySpec> MergesByKey(
        CategoryMapSpec spec, HashSet<string> external, ValidationContext<CategoryMapSpec> context)
    {
        var merges = new Dictionary<string, InternalCategorySpec>(StringComparer.Ordinal);

        foreach (var category in spec.InternalCategories ?? [])
        {
            foreach (var key in category?.Merges ?? [])
            {
                if (key is null || !external.Contains(key))
                {
                    context.AddFailure(
                        nameof(CategoryMapSpec.InternalCategories),
                        $"The internal category '{category!.Key}' merges '{key}', which the external tree lacks.");
                }
                else if (merges.TryGetValue(key, out var other))
                {
                    context.AddFailure(
                        nameof(CategoryMapSpec.InternalCategories),
                        $"The external category '{key}' is merged twice, by '{other.Key}' and '{category!.Key}'.");
                }
                else
                {
                    merges.Add(key, category!);
                }
            }
        }

        foreach (var (key, owner) in merges)
        {
            if (CategoryKey.ParentOf(key) is { } parent && CategoryKey.NearestAtOrAbove(parent, merges.ContainsKey) is { } above)
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.InternalCategories),
                    $"The merge '{key}' of '{owner.Key}' sits under the merge '{above}' of '{merges[above].Key}'.");
            }
        }

        return merges;
    }

    private static void ReportDeals(
        CategoryMapSpec spec, HashSet<string> external, ValidationContext<CategoryMapSpec> context)
    {
        var dealt = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in spec.Deals?.Keys ?? [])
        {
            if (external.Contains(key))
            {
                dealt.Add(key);
            }
            else
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.Deals), $"The deal of '{key}' names a category the external tree lacks.");
            }
        }

        foreach (var key in dealt)
        {
            if (CategoryKey.ParentOf(key) is { } parent && CategoryKey.NearestAtOrAbove(parent, dealt.Contains) is { } above)
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.Deals), $"The deal of '{key}' sits under the deal of '{above}'.");
            }
        }
    }

    private static HashSet<string> ExcludedKeys(
        CategoryMapSpec spec, HashSet<string> external, ValidationContext<CategoryMapSpec> context)
    {
        var left = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in spec.Excluded ?? [])
        {
            if (key is not null && external.Contains(key))
            {
                left.Add(key);
            }
            else
            {
                context.AddFailure(
                    nameof(CategoryMapSpec.Excluded),
                    $"The exclusion '{key}' names a category the external tree lacks.");
            }
        }

        return left;
    }
}
