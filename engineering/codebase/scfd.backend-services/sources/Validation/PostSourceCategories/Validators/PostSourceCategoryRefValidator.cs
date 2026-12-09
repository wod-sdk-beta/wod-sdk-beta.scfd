using FluentValidation;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

/// <summary>Validates a reference to one category of a post source's tree.</summary>
/// <remarks>A passing ref has a post source key, a defined layer and a key of the category key form. Whether the tree
/// has the key is a lookup in <see cref="PostSourceCategoryLayers"/>, not a validation.</remarks>
public sealed class PostSourceCategoryRefValidator : AbstractValidator<PostSourceCategoryRef>
{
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
            .Matches(CategoryConstants.KeyPattern)
            .WithMessage("Supply the category key as lowercase English kebab-case segments separated by '/'.");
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
