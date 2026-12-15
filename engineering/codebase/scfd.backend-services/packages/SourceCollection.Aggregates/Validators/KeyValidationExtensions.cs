using FluentValidation;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Validators;

/// <summary>Validates the text of a typed snake case key.</summary>
internal static class KeyValidationExtensions
{
    /// <summary>Requires a key's text: present, within its length and in its pattern.</summary>
    /// <typeparam name="T">The validated row.</typeparam>
    /// <param name="rule">The rule over the key's text.</param>
    /// <param name="maxLength">The key type's longest text.</param>
    /// <param name="pattern">The key type's pattern.</param>
    /// <returns>The rule, for chaining.</returns>
    public static IRuleBuilderOptions<T, string> MustBeKey<T>(this IRuleBuilder<T, string> rule, int maxLength, string pattern) =>
        rule
            .NotEmpty()
            .MaximumLength(maxLength)
            .Matches(pattern);
}
