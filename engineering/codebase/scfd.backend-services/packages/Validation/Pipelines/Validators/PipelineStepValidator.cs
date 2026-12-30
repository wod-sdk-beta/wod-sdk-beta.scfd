using System.Text.RegularExpressions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Pipelines.Validators;

/// <summary>Validates one step's overrides under the step's key.</summary>
internal sealed partial class PipelineStepValidator : AbstractValidator<KeyValuePair<string, StepOverride>>
{
    /// <summary>Creates the validator.</summary>
    public PipelineStepValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(step => step.Key)
            .Must((_, key, context) => IsKey(key, key, context))
            .WithText(PipelineErrorTexts.StepKeyMalformed)
            .OverridePropertyName(string.Empty);

        RuleFor(step => step.Value)
            .NotNull()
            .OverridePropertyName(string.Empty);

        When(step => step.Value is not null, () =>
        {
            RuleFor(step => step.Value.Lane)
                .Must((step, lane, context) => lane is null || IsKey(lane, step.Key, context))
                .WithText(PipelineErrorTexts.StepLaneMalformed)
                .OverridePropertyName(nameof(StepOverride.Lane));

            RuleFor(step => step.Value.MaxUsdPerMonth)
                .Must((step, cap, context) =>
                {
                    context.MessageFormatter.AppendArgument("Step", step.Key);
                    return cap is not < 0;
                })
                .WithText(PipelineErrorTexts.StepCapNegative)
                .OverridePropertyName(nameof(StepOverride.MaxUsdPerMonth));
        });
    }

    /// <summary>Whether a value has the form of a key; the rule's text names the step and the form.</summary>
    private static bool IsKey(
        string value,
        string step,
        ValidationContext<KeyValuePair<string, StepOverride>> context)
    {
        context.MessageFormatter.AppendArgument("Step", step).AppendArgument("Pattern", StepConstants.KeyPattern);
        return KeyRegex().IsMatch(value);
    }

    [GeneratedRegex(StepConstants.KeyPattern)]
    private static partial Regex KeyRegex();
}
