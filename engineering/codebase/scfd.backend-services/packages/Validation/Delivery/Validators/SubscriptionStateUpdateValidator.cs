using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates the state a subscription is asked to take.</summary>
internal sealed class SubscriptionStateUpdateValidator : AbstractValidator<SubscriptionStateUpdate>
{
    /// <summary>Creates the validator.</summary>
    public SubscriptionStateUpdateValidator()
    {
        RuleFor(update => update.Status)
            .IsInEnum()
            .WithText(SubscriptionErrorTexts.StateUnknown);
    }
}
