using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery.Extensions;

/// <summary>Validates the key of a post filter.</summary>
internal static class DeliveryFilterValidationExtensions
{
    /// <summary>Requires a key within its limit that names a filter of this host; a null is refused.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the key.</param>
    /// <param name="capabilities">What the host that delivers offers.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeDeliveryFilter<T>(
        this IRuleBuilder<T, string?> rule,
        IDeliveryCapabilities capabilities)
    {
        return rule
            .Must(key => !string.IsNullOrWhiteSpace(key) && key.Length <= DeliveryConstants.MaxFilterKeyLength && capabilities.HasFilter(key))
            .WithText(SubscriptionErrorTexts.FilterUnknown)
            .MustBeStorableText();
    }
}
