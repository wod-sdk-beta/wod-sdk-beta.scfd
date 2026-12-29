using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates the request to preview what a selector would deliver.</summary>
/// <seealso cref="SubscriptionSelectorValidator"/>
internal sealed class SubscriptionPreviewRequestValidator : AbstractValidator<SubscriptionPreviewRequest>
{
    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The clock the preview window is measured from.</param>
    public SubscriptionPreviewRequestValidator(IUtcClock clock)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.Selector)
            .NotNull()
            .WithText(SubscriptionErrorTexts.PreviewSelectorRequired)
            .SetValidator(new SubscriptionSelectorValidator());

        RuleFor(request => request.Samples)
            .InclusiveBetween(0, DeliveryConstants.MaxPreviewSamples)
            .WithText(SubscriptionErrorTexts.SamplesOutOfRange);

        RuleFor(request => request.Schema)
            .MustBeSubscriptionSchema();

        RuleFor(request => request.SinceUtc)
            .MustStartTheWindow(clock, SubscriptionErrorTexts.PreviewWindowInFuture, SubscriptionErrorTexts.PreviewWindowTooOld);
    }
}
