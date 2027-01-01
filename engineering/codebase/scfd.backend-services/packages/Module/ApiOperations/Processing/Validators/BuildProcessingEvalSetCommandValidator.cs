using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Commands;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Validators;

/// <summary>Validates the command that fills an eval set, before its handler.</summary>
internal sealed class BuildProcessingEvalSetCommandValidator : AbstractValidator<BuildProcessingEvalSetCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="request">The validator of the command's body.</param>
    public BuildProcessingEvalSetCommandValidator(FluentValidation.IValidator<PostEvalSetRequest> request)
    {
        this.RuleForPayload(command => command.Request, request);
    }
}
