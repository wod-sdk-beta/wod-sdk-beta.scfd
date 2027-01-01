using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

/// <summary>Validates the page of events a pull asks for.</summary>
internal sealed class DeliveryEventPageValidator : AbstractValidator<DeliveryEventPage>
{
    /// <summary>Creates the validator.</summary>
    public DeliveryEventPageValidator()
    {
        RuleFor(page => page.Limit)
            .InclusiveBetween(1, DeliveryConstants.MaxPullLimit)
            .WithText(RequestLimitErrorTexts.OutOfRange);
    }
}
