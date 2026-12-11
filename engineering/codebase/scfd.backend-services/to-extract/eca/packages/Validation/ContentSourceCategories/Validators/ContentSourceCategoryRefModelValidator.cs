using FluentValidation;
using FluentValidation.Results;
using WoD.Sdk.Beta.Be.Eca.Extensions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;

namespace WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Validators;

/// <summary>Validates a reference to one category of a content source.</summary>
public sealed class ContentSourceCategoryRefModelValidator : AbstractValidator<ContentSourceCategoryRefModel>
{
    private const int MaxKeyLength = 128;

    /// <summary>Initializes the rules for category references.</summary>
    public ContentSourceCategoryRefModelValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(category => category.Source)
            .MustBeAContentSourceKey();

        RuleFor(category => category.LayerType)
            .IsInEnum();

        RuleFor(category => category.Key)
            .NotEmpty()
            .MaximumLength(MaxKeyLength);
    }

    /// <inheritdoc />
    protected override bool PreValidate(ValidationContext<ContentSourceCategoryRefModel> context, ValidationResult result)
    {
        if (context.InstanceToValidate is not null)
            return true;

        result.Errors.Add(new ValidationFailure(string.Empty, "Supply a category reference.") { ErrorCode = "NotNullValidator" });
        return false;
    }
}
