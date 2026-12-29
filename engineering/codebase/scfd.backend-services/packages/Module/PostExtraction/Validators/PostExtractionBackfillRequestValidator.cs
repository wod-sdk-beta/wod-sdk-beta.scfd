using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction.Validators;

/// <summary>Validates which stored posts an extraction backfill is asked to queue.</summary>
internal sealed class PostExtractionBackfillRequestValidator : AbstractValidator<PostExtractionBackfillRequest>
{
    /// <summary>Creates the validator.</summary>
    public PostExtractionBackfillRequestValidator()
    {
        RuleFor(request => request.Limit)
            .InclusiveBetween(1, PostExtractionConstants.MaxBackfill)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
