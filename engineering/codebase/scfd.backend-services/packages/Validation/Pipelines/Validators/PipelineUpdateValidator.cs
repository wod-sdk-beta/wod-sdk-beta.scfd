using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates the changes to a pipeline.</summary>
/// <seealso cref="PipelineScopeValidator"/>
/// <seealso cref="ScheduleDeclarationValidator"/>
/// <seealso cref="PipelineLimitsValidator"/>
internal sealed class PipelineUpdateValidator : AbstractValidator<PipelineUpdate>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="capabilities">What the host that runs the pipeline offers.</param>
    public PipelineUpdateValidator(IPipelineCapabilities capabilities)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(update => update.Name)
            .MustBeName(PipelineConstants.MaxNameLength)
            .When(update => update.Name is not null);

        RuleFor(update => update.Scope)
            .NotNull()
            .SetValidator(new PipelineScopeValidator());

        this.RuleForSchedules(update => update.Schedules, capabilities);

        RuleFor(update => update.Limits!)
            .SetValidator(new PipelineLimitsValidator());
    }
}
