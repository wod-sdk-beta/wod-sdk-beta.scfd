using FluentValidation;
using FluentValidation.Results;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Foundation.Validation;

/// <summary>Builds and reads validation errors outside a validator.</summary>
public static class ValidationErrorExtensions
{
    /// <summary>Validates an instance and returns an error whose message is the sentences of its fields.</summary>
    /// <remarks>The message is what a log, a console verb or a caller in the process reads.</remarks>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="validator">The validator.</param>
    /// <param name="instance">The instance to validate.</param>
    /// <returns>The error, or null when the instance is valid.</returns>
    public static ValidationError? Check<T>(this Foundation.Validation.IValidator<T> validator, T instance)
    {
        ArgumentNullException.ThrowIfNull(validator);

        return validator.Validate(instance) is { } error ? error with { Message = error.Failures.Sentences() } : null;
    }

    /// <summary>Returns the messages of the failures as one text, each once.</summary>
    /// <param name="failures">The failures.</param>
    public static string Sentences(this IEnumerable<FieldError> failures)
    {
        return string.Join(' ', failures.Select(failure => failure.Message).Distinct(StringComparer.Ordinal));
    }

    /// <summary>Builds the error of one field that only the code beside the stored data can judge.</summary>
    /// <param name="text">The declared text.</param>
    /// <param name="property">The member path, as a validator names it.</param>
    /// <param name="arguments">The text's arguments, by name.</param>
    public static ValidationError ToFieldError(
        this ErrorText text,
        string property,
        params ReadOnlySpan<(string Name, object? Value)> arguments)
    {
        ArgumentNullException.ThrowIfNull(text);

        var message = text.ToError(AppErrorType.Validation, arguments).Message;
        return ValidationError.From([new FieldError { Property = property, Code = text.Key, Message = message, Params = Operands(arguments) }])
            with { Message = message };
    }

    /// <summary>Reports a broken rule at one item of the list the rule reads.</summary>
    /// <remarks>The path starts at the validated object: <c>{context.PropertyPath}[2].Type</c>.</remarks>
    /// <typeparam name="T">The validated type.</typeparam>
    /// <param name="context">The context of the rule.</param>
    /// <param name="property">The member path.</param>
    /// <param name="text">The declared text.</param>
    /// <param name="arguments">The text's arguments, by name.</param>
    public static void AddFailure<T>(
        this ValidationContext<T> context,
        string property,
        ErrorText text,
        params ReadOnlySpan<(string Name, object? Value)> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(text);

        context.AddFailure(new ValidationFailure(property, text.ToError(AppErrorType.Validation, arguments).Message)
        {
            ErrorCode = text.Key, FormattedMessagePlaceholderValues = Operands(arguments),
        });
    }

    private static Dictionary<string, object> Operands(ReadOnlySpan<(string Name, object? Value)> arguments)
    {
        var operands = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, value) in arguments)
            operands[name] = value ?? string.Empty;

        return operands;
    }
}
