using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Runs.Validators;

/// <summary>Validates the queuing of a pipeline run.</summary>
internal sealed class StartRunRequestValidator : AbstractValidator<StartRunRequest>
{
    /// <summary>Creates the validator.</summary>
    public StartRunRequestValidator()
    {
        RuleFor(request => request.Type)
            .IsInEnum()
            .WithText(RunErrorTexts.WorkKindUnknown);
    }
}
