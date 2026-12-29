using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates a selector's include and exclude lists of source refs.</summary>
/// <seealso cref="SelectorContentSourceRefValidator"/>
internal sealed class SelectorContentSourcesValidator : AbstractValidator<SelectorContentSources>
{
    /// <summary>Creates the validator.</summary>
    public SelectorContentSourcesValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(sources => sources.Include)
            .Must((_, refs, context) => IsWithinRefs(context, refs))
            .WithText(SelectorErrorTexts.TooManyIncludedRefs)
            .DependentRules(() => RuleForEach(sources => sources.Include)
                .Cascade(CascadeMode.Continue)
                .SetValidator(new SelectorContentSourceRefValidator()));

        RuleFor(sources => sources.Exclude)
            .Must((_, refs, context) => IsWithinRefs(context, refs))
            .WithText(SelectorErrorTexts.TooManyExcludedRefs)
            .DependentRules(() => RuleForEach(sources => sources.Exclude)
                .Cascade(CascadeMode.Continue)
                .ChildRules(reference =>
                {
                    reference.RuleForOneTarget();
                    reference.RuleFor(excluded => excluded.Context)
                        .Must(context => context is null || context.Count == 0)
                        .WithText(SelectorErrorTexts.ExcludedRefContext)
                        .When(SelectorContentSourceRefValidationExtensions.HasOneTarget);
                }));
    }

    private static bool IsWithinRefs(ValidationContext<SelectorContentSources> context, IReadOnlyList<SelectorContentSourceRef> refs)
    {
        context.MessageFormatter.AppendArgument("MaxCount", SelectorRules.MaxRefs);
        return SelectorRules.Refs(refs).Count <= SelectorRules.MaxRefs;
    }
}
