using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Validators;

/// <summary>Validates how many of a source's newest posts a caller asks for.</summary>
internal sealed class ContentSourcePostListPageValidator : AbstractValidator<ContentSourcePostListPage>
{
    /// <summary>Creates the validator.</summary>
    public ContentSourcePostListPageValidator()
    {
        RuleFor(page => page.Limit)
            .InclusiveBetween(1, PostQueryConstants.MaxPostsLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
