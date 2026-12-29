using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts.Models;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts.Validators;

/// <summary>Validates the page a caller asks for of a post's processing results.</summary>
internal sealed class PostProcessingPageValidator : AbstractValidator<PostProcessingPage>
{
    /// <summary>Creates the validator.</summary>
    public PostProcessingPageValidator()
    {
        RuleFor(page => page.Limit)
            .InclusiveBetween(1, PostProcessingPage.MaxLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
