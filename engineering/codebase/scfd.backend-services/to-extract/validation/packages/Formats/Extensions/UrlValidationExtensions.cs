using FluentValidation;

namespace WoW.Two.Sdk.Beta.Be.Validation.Formats.Extensions;

/// <summary>Extends FluentValidation rule builders with the form checks of an http address.</summary>
public static class UrlValidationExtensions
{
    /// <summary>Requires an absolute http or https address.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustBeHttpUrl<T>(this IRuleBuilder<T, Uri> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(url => url.IsAbsoluteUri && (url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps))
            .WithMessage("'{PropertyName}' must be an absolute http or https address.");
    }

    /// <summary>Requires an address that carries no user information.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustHaveNoUserInfo<T>(this IRuleBuilder<T, Uri> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(url => url.UserInfo.Length == 0)
            .WithMessage("'{PropertyName}' must not carry user information.");
    }

    /// <summary>Requires an address that names its host by DNS name, not by an IP literal.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustNotUseIpLiteralHost<T>(this IRuleBuilder<T, Uri> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(url => url.HostNameType is not (UriHostNameType.IPv4 or UriHostNameType.IPv6))
            .WithMessage("'{PropertyName}' must name its host by DNS name, not by an IP address.");
    }

    /// <summary>Requires an address that carries no fragment.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustHaveNoFragment<T>(this IRuleBuilder<T, Uri> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(url => !url.AbsoluteUri.Contains('#'))
            .WithMessage("'{PropertyName}' must not carry a fragment.");
    }

    /// <summary>Requires an address written exactly as its own absolute form.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustBeAbsoluteForm<T>(this IRuleBuilder<T, Uri> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(url => string.Equals(url.OriginalString, url.AbsoluteUri, StringComparison.Ordinal))
            .WithMessage("'{PropertyName}' must be written exactly as its absolute form.");
    }

    /// <summary>Requires an address whose absolute form fits a length.</summary>
    /// <param name="rule">The rule builder of the address member.</param>
    /// <param name="maxLength">The longest absolute form allowed, in characters.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, Uri> MustFitLength<T>(this IRuleBuilder<T, Uri> rule, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);

        return rule
            .Must(url => url.AbsoluteUri.Length <= maxLength)
            .WithMessage($"'{{PropertyName}}' must be at most {maxLength} characters long.");
    }
}
