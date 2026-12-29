using System.Linq.Expressions;
using FluentValidation;

namespace WoD.Sdk.Beta.Be.Foundation.Validation;

/// <summary>Validates the body a command carries.</summary>
public static class PayloadRuleExtensions
{
    /// <summary>Applies the body's own validator; its field paths start at the body, not at the command's member.</summary>
    /// <typeparam name="TCommand">The command type.</typeparam>
    /// <typeparam name="TPayload">The body type.</typeparam>
    /// <param name="validator">The command's validator.</param>
    /// <param name="payload">The command's member that holds the body.</param>
    /// <param name="payloadValidator">The body's validator.</param>
    public static void RuleForPayload<TCommand, TPayload>(
        this AbstractValidator<TCommand> validator,
        Expression<Func<TCommand, TPayload>> payload,
        FluentValidation.IValidator<TPayload> payloadValidator)
    {
        ArgumentNullException.ThrowIfNull(validator);

        validator.RuleFor(payload).SetValidator(payloadValidator).OverridePropertyName(string.Empty);
    }
}
