using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates the declaration of a pipeline.</summary>
/// <seealso cref="PipelineScopeValidator"/>
/// <seealso cref="ScheduleDeclarationValidator"/>
/// <seealso cref="PipelineStepValidator"/>
/// <seealso cref="PipelineLimitsValidator"/>
internal sealed class PipelineDeclarationValidator : AbstractValidator<PipelineDeclaration>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="capabilities">What the host that runs the pipeline offers.</param>
    public PipelineDeclarationValidator(IPipelineCapabilities capabilities)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(declaration => declaration.Name)
            .MustBeName(PipelineConstants.MaxNameLength)
            .When(declaration => declaration.Name is not null);

        RuleFor(declaration => declaration.Scope!)
            .SetValidator(new PipelineScopeValidator());

        this.RuleForSchedules(declaration => declaration.Schedules, capabilities);

        RuleFor(declaration => declaration.Steps)
            .NotNull()
            .MustHaveAtMost(PipelineConstants.MaxSteps)
            .DependentRules(() => RuleForEach(declaration => declaration.Steps)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, step, _) => $"[{step.Key}]")
                .SetValidator(new PipelineStepValidator()));

        RuleFor(declaration => declaration.Limits)
            .NotNull()
            .SetValidator(new PipelineLimitsValidator());
    }
}
