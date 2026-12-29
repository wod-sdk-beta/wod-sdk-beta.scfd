using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Validators;

/// <summary>Validates the request to compare a selector with a post filter.</summary>
internal sealed class SelectorDiffRequestValidator : AbstractValidator<SelectorDiffRequest>
{
    private const int MaxItems = 1_000;

    /// <summary>Creates the validator.</summary>
    /// <param name="clock">The clock the diff window is measured from.</param>
    /// <param name="capabilities">What the host that delivers offers.</param>
    public SelectorDiffRequestValidator(IUtcClock clock, IDeliveryCapabilities capabilities)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(request => request.FilterKey)
            .MustBeDeliveryFilter(capabilities);

        RuleFor(request => request.Limit)
            .InclusiveBetween(1, MaxItems)
            .WithText(RequestLimitErrorTexts.OutOfRange);

        RuleFor(request => request.SinceUtc)
            .MustStartTheWindow(clock, SubscriptionOperationErrorTexts.DiffWindowInFuture, SubscriptionOperationErrorTexts.DiffWindowTooOld);
    }
}
