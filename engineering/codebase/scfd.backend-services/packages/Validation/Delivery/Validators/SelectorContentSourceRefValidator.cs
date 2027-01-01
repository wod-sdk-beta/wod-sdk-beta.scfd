using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates one included source ref and the context it gives the events it admits.</summary>
internal sealed class SelectorContentSourceRefValidator : AbstractValidator<SelectorContentSourceRef>
{
    /// <summary>Creates the validator.</summary>
    public SelectorContentSourceRefValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        this.RuleForOneTarget();

        When(SelectorContentSourceRefValidationExtensions.HasOneTarget, () => RuleFor(reference => reference.Context)
            .MustHaveAtMost(SelectorRules.MaxRefContext)
            .WithText(SelectorErrorTexts.TooManyContextPairs)
            .DependentRules(() => RuleForEach(reference => reference.Context)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, pair, _) => $"[{pair.Key}]")
                .Must((_, pair, context) =>
                {
                    context.MessageFormatter.AppendArgument("ContextKey", pair.Key).AppendArgument("MaxLength", SelectorRules.MaxContextKeyLength);
                    return HasKey(pair.Key);
                })
                .WithText(SelectorErrorTexts.ContextKeyLength)
                .Must((_, pair, context) =>
                {
                    context.MessageFormatter.AppendArgument("ContextKey", pair.Key).AppendArgument("MaxLength", SelectorRules.MaxContextValueLength);
                    return !HasKey(pair.Key) || pair.Value is not null && pair.Value.Length <= SelectorRules.MaxContextValueLength;
                })
                .WithText(SelectorErrorTexts.ContextValueTooLong)
                .MustBeStorableText(pair => [pair.Key, pair.Value])));
    }

    private static bool HasKey(string key)
    {
        return !string.IsNullOrWhiteSpace(key) && key.Length <= SelectorRules.MaxContextKeyLength;
    }
}
