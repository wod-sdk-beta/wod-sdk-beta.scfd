using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates a post source's own category tree specification.</summary>
/// <remarks>
/// A passing spec may load a <see cref="ExternalCategoryTree"/>, which checks none of this data again. The spec holds
/// no host, so a route is checked as a relative path here; its host is matched against the post source's URL when the
/// tree loads.
///
/// Nested validators, outer to inner:
///
/// | Member | Validator |
/// |---|---|
/// | <see cref="ExternalCategoryTreeSpec.Categories"/> | <see cref="ExternalCategorySpecValidator"/> |
///
/// Extending <see cref="ExternalCategorySpec"/> requires updating its validator.
/// </remarks>
public sealed class ExternalCategoryTreeSpecValidator : AbstractValidator<ExternalCategoryTreeSpec>
{
    /// <summary>Initializes the rules for external category tree specifications.</summary>
    public ExternalCategoryTreeSpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.PostSourceKey)
            .MustBeAPostSourceKey();

        RuleFor(spec => spec.Categories)
            .NotNull();

        RuleForEach(spec => spec.Categories)
            .NotNull()
            .SetValidator(new ExternalCategorySpecValidator());

        RuleFor(spec => spec.Categories)
            .MustFormACategoryTree();

        RuleFor(spec => spec.Categories)
            .Custom((categories, context) =>
            {
                foreach (var failure in NativeIdFailures(categories))
                    context.AddFailure(failure);
            });

        RuleFor(spec => spec.Categories)
            .Custom((categories, context) =>
            {
                foreach (var failure in RouteFailures(categories))
                    context.AddFailure(failure);
            });
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<ExternalCategoryTreeSpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category tree specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }

    private static IEnumerable<string> NativeIdFailures(IReadOnlyList<ExternalCategorySpec>? categories)
    {
        if (categories is null)
            yield break;

        var nativeIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var category in categories)
        {
            if (category?.NativeId is { } nativeId && !nativeIds.Add(nativeId))
                yield return $"The native id '{nativeId}' of category '{category.Key}' repeats.";
        }
    }

    private static IEnumerable<string> RouteFailures(IReadOnlyList<ExternalCategorySpec>? categories)
    {
        if (categories is null)
            yield break;

        var paths = new HashSet<string>(StringComparer.Ordinal);

        foreach (var category in categories)
        {
            if (category?.Route is not { } route)
                continue;

            if (CategoryRoute.RelativePathOf(route) is not { } path)
                yield return $"The route '{route}' of category '{category.Key}' is not a relative path.";
            else if (!paths.Add(path))
                yield return $"The route '{route}' of category '{category.Key}' repeats.";
        }
    }
}
