using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates one category's declaration specification in a source's internal tree.</summary>
/// <remarks>The checks that need the external tree, such as the merges, belong to
/// <see cref="CategoryMapSpecValidator"/>.</remarks>
public sealed class InternalCategorySpecValidator : AbstractValidator<InternalCategorySpec>
{
    /// <summary>Initializes the rules for internal category specifications.</summary>
    public InternalCategorySpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeCategoryKey();

        RuleFor(spec => spec.Labels)
            .NotNull();

        RuleFor(spec => spec.Merges)
            .NotNull();
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<InternalCategorySpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
