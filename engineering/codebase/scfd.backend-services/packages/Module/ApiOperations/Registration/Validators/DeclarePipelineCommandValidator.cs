using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Validators;

/// <summary>Validates the command that declares a pipeline, before its handler.</summary>
internal sealed class DeclarePipelineCommandValidator : AbstractValidator<DeclarePipelineCommand>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="declaration">The validator of the command's body.</param>
    public DeclarePipelineCommandValidator(FluentValidation.IValidator<PipelineDeclaration> declaration)
    {
        this.RuleForPayload(command => command.Declaration, declaration);
    }
}
