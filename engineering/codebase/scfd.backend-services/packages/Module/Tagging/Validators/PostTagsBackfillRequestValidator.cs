using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging.Validators;

/// <summary>Validates which stored posts a tag backfill is asked to queue.</summary>
internal sealed class PostTagsBackfillRequestValidator : AbstractValidator<PostTagsBackfillRequest>
{
    /// <summary>Creates the validator.</summary>
    public PostTagsBackfillRequestValidator()
    {
        RuleFor(request => request.Limit)
            .InclusiveBetween(1, PostTagsConstants.MaxBackfill)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
