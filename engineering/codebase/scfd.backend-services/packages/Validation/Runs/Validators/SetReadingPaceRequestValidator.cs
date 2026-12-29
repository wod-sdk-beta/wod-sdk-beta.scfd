using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoD.Sdk.Beta.Be.Scfd.Runs.Validators;

/// <summary>Validates the reading pace of a source's host.</summary>
internal sealed class SetReadingPaceRequestValidator : AbstractValidator<SetReadingPaceRequest>
{
    /// <summary>Creates the validator.</summary>
    public SetReadingPaceRequestValidator()
    {
        RuleFor(request => request.MinDelayMs)
            .InclusiveBetween(ReadingPaceConstants.MinDelayMs, ReadingPaceConstants.MaxDelayMs)
            .WithText(RunErrorTexts.ReadingPaceOutOfRange);
    }
}
