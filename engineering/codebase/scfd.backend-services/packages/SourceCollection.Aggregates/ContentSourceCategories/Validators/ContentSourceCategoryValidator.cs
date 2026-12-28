using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Validators;

/// <summary>Validates a content source category row before it is written.</summary>
internal sealed class ContentSourceCategoryValidator : AbstractValidator<ContentSourceCategoryEntity>
{
    /// <summary>Creates the validator with the category's rules.</summary>
    public ContentSourceCategoryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(category => category.Id)
            .NotEmpty();

        RuleFor(category => category.ContentSourceId)
            .NotEmpty();

        RuleFor(category => category.ContentSourceKey.Value)
            .MustBeKey(ContentSourceKey.MaxLength, ContentSourceKey.Pattern);

        RuleFor(category => category.CategorySetKey!)
            .MustBeKey(ContentSourceKey.MaxLength, ContentSourceKey.Pattern)
            .When(category => category.CategorySetKey is not null);

        RuleFor(category => category.Route)
            .NotEmpty()
            .Matches(ContentSourceCategoryConstants.RoutePattern)
            .When(category => category.Route is not null);
    }
}
