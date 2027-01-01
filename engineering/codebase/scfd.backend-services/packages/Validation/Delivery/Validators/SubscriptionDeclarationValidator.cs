using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates the declaration of a subscription: a pipeline's channel, or a selector with its name.</summary>
/// <seealso cref="SubscriptionSelectorValidator"/>
internal sealed class SubscriptionDeclarationValidator : AbstractValidator<SubscriptionDeclaration>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The clock a backfill bound is judged by.</param>
    /// <param name="capabilities">What the host that delivers offers.</param>
    public SubscriptionDeclarationValidator(IUtcClock clock, IDeliveryCapabilities capabilities)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(declaration => declaration.Context)
            .NotNull()
            .WithText(SubscriptionErrorTexts.DeclarationRequired)
            .MustHaveAtMost(DeliveryConstants.MaxContextPairs)
            .WithText(SubscriptionErrorTexts.ContextOutOfLimits)
            .DependentRules(() => RuleForEach(declaration => declaration.Context)
                .Cascade(CascadeMode.Continue)
                .OverrideIndexer((_, _, pair, _) => $"[{pair.Key}]")
                .Must((_, pair, context) =>
                {
                    context.MessageFormatter.AppendArgument("MaxKeyLength", DeliveryConstants.MaxContextKeyLength)
                        .AppendArgument("MaxValueLength", DeliveryConstants.MaxContextValueLength);
                    return IsWithinLimits(pair);
                })
                .WithText(SubscriptionErrorTexts.ContextOutOfLimits)
                .MustBeStorableText(pair => [pair.Key, pair.Value]));

        When(declaration => declaration.Selector is null, () =>
        {
            RuleFor(declaration => declaration.PipelineId)
                .NotNull()
                .WithText(SubscriptionErrorTexts.PipelineRequired);
            RuleFor(declaration => declaration.Name)
                .Null()
                .WithText(SubscriptionErrorTexts.NameWithoutSelector);
        });

        When(declaration => declaration.Selector is not null, () =>
        {
            RuleFor(declaration => declaration.PipelineId)
                .Null()
                .WithText(SubscriptionErrorTexts.SelectorWithPipeline);
            RuleFor(declaration => declaration.FilterKey)
                .Null()
                .WithText(SubscriptionErrorTexts.SelectorWithFilter);
            RuleFor(declaration => declaration.Name)
                .Must(SelectorRules.IsName)
                .WithText(SubscriptionErrorTexts.NameMalformed);
        });

        RuleFor(declaration => declaration.BackfillModeType)
            .IsInEnum()
            .WithText(SubscriptionErrorTexts.BackfillBoundMismatch);

        RuleFor(declaration => declaration.BackfillSinceUtc)
            .Must((declaration, since) => !Enum.IsDefined(declaration.BackfillModeType)
                || declaration.BackfillModeType == BackfillModeType.Since == since.HasValue)
            .WithText(SubscriptionErrorTexts.BackfillBoundMismatch)
            .Must(since => since is null || since <= clock.UtcNow)
            .WithText(SubscriptionErrorTexts.BackfillInFuture);

        RuleFor(declaration => declaration.Schema)
            .MustBeSubscriptionSchema();

        When(declaration => declaration.Selector is null && declaration.FilterKey is not null, () =>
            RuleFor(declaration => declaration.FilterKey)
                .MustBeDeliveryFilter(capabilities));

        RuleFor(declaration => declaration.Selector!)
            .SetValidator(new SubscriptionSelectorValidator());
    }

    private static bool IsWithinLimits(KeyValuePair<string, string> pair)
    {
        return !string.IsNullOrWhiteSpace(pair.Key)
            && pair.Key.Length <= DeliveryConstants.MaxContextKeyLength && pair.Value is not null
            && pair.Value.Length <= DeliveryConstants.MaxContextValueLength;
    }
}
