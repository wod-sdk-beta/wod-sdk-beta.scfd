using FluentValidation;

namespace WoW.Two.Sdk.Beta.Be.Validation.Formats.Extensions;

/// <summary>Extends FluentValidation rule builders with the text-form checks.</summary>
public static class TextValidationExtensions
{
    /// <summary>Requires the text to carry no leading or trailing whitespace.</summary>
    /// <param name="rule">The rule builder of the text member.</param>
    /// <param name="message">The failure message.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, string> MustBeTrimmed<T>(this IRuleBuilder<T, string> rule, string message)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .Must(value => value.AsSpan().Trim().Length == value.Length)
            .WithMessage(message);
    }
}
