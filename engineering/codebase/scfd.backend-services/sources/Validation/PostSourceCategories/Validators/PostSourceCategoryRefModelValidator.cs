using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates a reference to one category of a post source.</summary>
public sealed class PostSourceCategoryRefModelValidator : AbstractValidator<PostSourceCategoryRefModel>
{
    private const int MaxKeyLength = 128;

    /// <summary>Initializes the rules for category references.</summary>
    public PostSourceCategoryRefModelValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(category => category.Source)
            .MustBeAPostSourceKey();

        RuleFor(category => category.LayerType)
            .IsInEnum();

        RuleFor(category => category.Key)
            .NotEmpty()
            .MaximumLength(MaxKeyLength);
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<PostSourceCategoryRefModel> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category reference.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
