using FluentValidation;

namespace WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

/// <summary>Validates key text against the format defined by its key type.</summary>
public static class KeyValidationExtensions
{
    /// <summary>Requires nonempty key text within the length limit and matching the supplied pattern.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the key's text.</param>
    /// <param name="maxLength">The key type's longest text.</param>
    /// <param name="pattern">The key type's pattern.</param>
    /// <returns>The rule, for chaining.</returns>
    public static IRuleBuilderOptions<T, string> MustBeKey<T>(
        this IRuleBuilder<T, string> rule,
        int maxLength,
        string pattern)
    {
        return rule
            .NotEmpty()
            .MaximumLength(maxLength)
            .Matches(pattern);
    }
}
