using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates a reference to one category of a post source.</summary>
public sealed class PostSourceCategoryRefValidator : AbstractValidator<PostSourceCategoryRef>
{
    private const int MaxKeyLength = 128;

    /// <summary>Initializes the rules for category references.</summary>
    public PostSourceCategoryRefValidator()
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
    protected override bool PreValidate(ValidationContext<PostSourceCategoryRef> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category reference.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
