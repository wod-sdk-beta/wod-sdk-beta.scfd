using FluentValidation;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Extensions;

/// <summary>Extends FluentValidation rule builders with the checks of a post source's platform.</summary>
public static class PostSourceAddressValidationExtensions
{
    /// <summary>Requires an address that is exactly its platform's: the platform's prefix, a handle it accepts and its suffix; a type with no address shape passes.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <param name="type">Reads the post source type from the validated object.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustBeAPlatformAddress<T>(this IRuleBuilder<T, Uri> rule, Func<T, PostSourceType> type)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(type);

        return rule
            .Must((instance, url) => !PostSourceTypeConstants.AddressShapes.TryGetValue(type(instance), out var shape) || shape.Matches(url))
            .WithMessage("'{PropertyName}' must be exactly the platform's address.");
    }
}
