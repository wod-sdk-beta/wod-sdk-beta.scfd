using FluentValidation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

/// <summary>Extends FluentValidation rule builders with the post source key check.</summary>
public static class PostSourceKeyRuleExtensions
{
    /// <summary>Requires the text to be a post source key: trimmed, within the key length and in lowercase
    /// snake_case.</summary>
    /// <param name="rule">The rule builder of the post source key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    /// <remarks>The rule stops at its first failure only under a validator that sets
    /// <see cref="AbstractValidator{T}.RuleLevelCascadeMode"/> to <see cref="CascadeMode.Stop"/>.</remarks>
    public static IRuleBuilderOptions<T, string> MustBeAPostSourceKey<T>(this IRuleBuilder<T, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .NotEmpty()
            .MaximumLength(PostSourceSpecConstants.MaxKeyLength)
            .MustBeTrimmed("Supply the post source key without leading or trailing whitespace.")
            .Matches(PostSourceSpecConstants.KeyPattern)
            .WithMessage("Supply the post source key in lowercase snake_case.");
    }
}
