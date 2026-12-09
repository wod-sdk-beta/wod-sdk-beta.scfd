using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates one category's declaration specification in a source's external tree.</summary>
/// <remarks>The checks that need the whole tree, such as repeats and routes, belong to
/// <see cref="ExternalCategoryTreeSpecValidator"/>.</remarks>
public sealed class ExternalCategorySpecValidator : AbstractValidator<ExternalCategorySpec>
{
    /// <summary>Initializes the rules for external category specifications.</summary>
    public ExternalCategorySpecValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(spec => spec.Key)
            .MustBeCategoryKey();

        RuleFor(spec => spec.NativeId)
            .NotEmpty()
            .MustBeTrimmed("Supply the category's native id without leading or trailing whitespace.");

        RuleFor(spec => spec.Labels)
            .NotNull();

        RuleFor(spec => spec.Route)
            .NotNull();
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<ExternalCategorySpec> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category specification.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
