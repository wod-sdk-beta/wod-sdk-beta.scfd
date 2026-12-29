using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Validators;

/// <summary>Validates how much a backfill queues.</summary>
internal sealed class SubjectBackfillRequestValidator : AbstractValidator<SubjectBackfillRequest>
{
    /// <summary>Creates the validator.</summary>
    public SubjectBackfillRequestValidator()
    {
        RuleFor(request => request.Limit)
            .InclusiveBetween(1, SubjectBackfillRequest.MaxLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
