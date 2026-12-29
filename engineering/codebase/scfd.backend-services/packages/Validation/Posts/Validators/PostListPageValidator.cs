using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Posts.Validators;

/// <summary>Validates how many posts a caller asks a list for.</summary>
internal sealed class PostListPageValidator : AbstractValidator<PostListPage>
{
    /// <summary>Creates the validator.</summary>
    public PostListPageValidator()
    {
        RuleFor(page => page.Limit)
            .InclusiveBetween(1, PostListPage.MaxLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
