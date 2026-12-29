using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates a change of a subscription's selector.</summary>
/// <seealso cref="SubscriptionSelectorValidator"/>
internal sealed class SelectorUpdateValidator : AbstractValidator<SelectorUpdate>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The clock the change window is measured from.</param>
    public SelectorUpdateValidator(IUtcClock clock)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(update => update.Selector)
            .NotNull()
            .WithText(SubscriptionErrorTexts.SelectorRequired)
            .SetValidator(new SubscriptionSelectorValidator());

        RuleFor(update => update.UpdatedBy)
            .MaximumLength(DeliveryConstants.MaxUpdatedByLength)
            .WithText(SubscriptionErrorTexts.UpdatedByTooLong)
            .MustBeStorableText();

        RuleFor(update => update.WindowSinceUtc)
            .MustStartTheWindow(clock, SubscriptionErrorTexts.WindowInFuture, SubscriptionErrorTexts.WindowTooOld);
    }
}
