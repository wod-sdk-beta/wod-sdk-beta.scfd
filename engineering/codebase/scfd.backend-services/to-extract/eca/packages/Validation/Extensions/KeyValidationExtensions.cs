using FluentValidation;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace WoD.Sdk.Beta.Be.Eca.Extensions;

/// <summary>Extends FluentValidation rule builders with the SCFD key checks, each calling its key type's own format rule.</summary>
public static class KeyValidationExtensions
{
    /// <summary>Requires the key to be a content source key.</summary>
    /// <param name="rule">The rule builder of the content source key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, ContentSourceKey> MustBeAContentSourceKey<T>(this IRuleBuilder<T, ContentSourceKey> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(key => ContentSourceKey.IsValid(key.Value))
            .WithMessage("Supply the content source key in lowercase snake_case.");
    }

    /// <summary>Requires the key to be an organization key, which a content publisher shares.</summary>
    /// <param name="rule">The rule builder of the organization key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, OrganizationKey> MustBeAnOrganizationKey<T>(this IRuleBuilder<T, OrganizationKey> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(key => OrganizationKey.IsValid(key.Value))
            .WithMessage("Supply the organization key in lowercase snake_case.");
    }
}
