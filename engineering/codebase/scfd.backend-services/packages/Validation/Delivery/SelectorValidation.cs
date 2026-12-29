using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Validators;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Judges a selector where no container is at hand, such as a boot check.</summary>
public static class SelectorValidation
{
    private static readonly FluentValidationAdapter<SubscriptionSelector> Selector = new([new SubscriptionSelectorValidator()]);

    /// <summary>Returns the error of every field the selector rules refuse, or null when the selector passes them.</summary>
    /// <remarks>Judges no store state; the taxonomy keys and refs it names are checked beside the store.</remarks>
    /// <param name="selector">The selector as written; case, spaces and repeats pass.</param>
    public static ValidationError? Check(SubscriptionSelector selector)
    {
        ArgumentNullException.ThrowIfNull(selector);

        return Selector.Check(selector);
    }
}
