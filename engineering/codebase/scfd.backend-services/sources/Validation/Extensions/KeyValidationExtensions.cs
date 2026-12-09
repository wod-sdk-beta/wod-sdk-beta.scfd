using FluentValidation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Extensions;

/// <summary>Extends FluentValidation rule builders with the SCFD key checks.</summary>
public static class KeyValidationExtensions
{
    /// <summary>Requires the text to be a post source key.</summary>
    /// <param name="rule">The rule builder of the post source key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, string> MustBeAPostSourceKey<T>(this IRuleBuilder<T, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .NotEmpty()
            .MaximumLength(PostSourceConstants.MaxKeyLength)
            .Matches(PostSourceConstants.KeyPattern)
            .WithMessage("Supply the post source key in lowercase snake_case.");
    }

    /// <summary>Requires the text to be a post publisher key.</summary>
    /// <param name="rule">The rule builder of the post publisher key member.</param>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <returns>The rule builder options, for chaining.</returns>
    public static IRuleBuilderOptions<T, string> MustBeAPostPublisherKey<T>(this IRuleBuilder<T, string> rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule
            .NotEmpty()
            .MaximumLength(PostPublisherConstants.MaxKeyLength)
            .Matches(PostPublisherConstants.KeyPattern)
            .WithMessage("Supply the publisher key in lowercase snake_case.");
    }
}
