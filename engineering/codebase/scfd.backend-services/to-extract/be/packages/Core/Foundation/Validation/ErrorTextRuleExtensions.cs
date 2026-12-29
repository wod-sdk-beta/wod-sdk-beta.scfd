using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Foundation.Validation;

/// <summary>Gives a validation rule a declared error text.</summary>
public static class ErrorTextRuleExtensions
{
    /// <summary>Answers a broken rule with the text: its key as the code, its default text as the message.</summary>
    /// <remarks>The text's arguments take the validator's operand names, such as <c>{MaxLength}</c>.</remarks>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <typeparam name="TProperty">The validated member's type.</typeparam>
    /// <param name="rule">The rule, right after the validator the text belongs to.</param>
    /// <param name="text">The declared text.</param>
    public static IRuleBuilderOptions<T, TProperty> WithText<T, TProperty>(this IRuleBuilderOptions<T, TProperty> rule, ErrorText text)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(text);

        return rule.WithErrorCode(text.Key).WithMessage(text.Text);
    }
}
