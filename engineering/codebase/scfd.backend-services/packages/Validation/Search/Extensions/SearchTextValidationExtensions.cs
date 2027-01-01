using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace WoD.Sdk.Beta.Be.Scfd.Search.Extensions;

/// <summary>Holds what a text a search reads takes, beyond what the store takes.</summary>
internal static class SearchTextValidationExtensions
{
    /// <summary>Refuses U+FFFE, which <see cref="string.Normalize()"/> throws on; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the text.</param>
    internal static IRuleBuilderOptions<T, string?> MustBeSearchableText<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must(text => text?.Contains('\uFFFE', StringComparison.Ordinal) != true)
            .WithText(PostSearchErrorTexts.TextUnreadable);
    }
}
