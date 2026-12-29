using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates a pipeline's per-run limits.</summary>
internal sealed class PipelineLimitsValidator : AbstractValidator<PipelineLimits>
{
    /// <summary>Creates the validator.</summary>
    public PipelineLimitsValidator()
    {
        RuleFor(limits => limits.PageSize)
            .InclusiveBetween(1, PipelineConstants.MaxPageSize)
            .WithText(PipelineErrorTexts.PageSizeOutOfRange);

        RuleFor(limits => limits.MaxPages)
            .InclusiveBetween(1, PipelineConstants.MaxPagesCap)
            .WithText(PipelineErrorTexts.MaxPagesOutOfRange);

        RuleFor(limits => limits.MaxItems)
            .InclusiveBetween(1, PipelineConstants.MaxItemsCap)
            .WithText(PipelineErrorTexts.MaxItemsOutOfRange);

        RuleFor(limits => limits.MaxRequests)
            .GreaterThan(0)
            .WithText(PipelineErrorTexts.RunBudgetNotPositive);

        RuleFor(limits => limits.MaxBytes)
            .GreaterThan(0)
            .WithText(PipelineErrorTexts.RunBudgetNotPositive);

        RuleFor(limits => limits.MaxDuration)
            .GreaterThan(TimeSpan.Zero)
            .WithText(PipelineErrorTexts.RunBudgetNotPositive);

        RuleFor(limits => limits.MaxProbes)
            .GreaterThan(0)
            .WithText(PipelineErrorTexts.RunBudgetNotPositive);
    }
}
