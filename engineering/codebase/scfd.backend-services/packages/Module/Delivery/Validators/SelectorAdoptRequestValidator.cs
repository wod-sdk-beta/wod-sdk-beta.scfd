using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Validators;

/// <summary>Validates the request to carry other subscriptions' posts into one.</summary>
internal sealed class SelectorAdoptRequestValidator : AbstractValidator<SelectorAdoptRequest>
{
    /// <summary>Creates the validator.</summary>
    public SelectorAdoptRequestValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.FromSubscriptionIds)
            .NotNull()
            .WithText(SubscriptionOperationErrorTexts.AdoptionSourcesRequired)
            .NotEmpty()
            .WithText(SubscriptionOperationErrorTexts.AdoptionSourcesEmpty)
            .Must((request, from) => !from.Contains(request.IntoSubscriptionId))
            .WithText(SubscriptionOperationErrorTexts.AdoptionOfItself);
    }
}
