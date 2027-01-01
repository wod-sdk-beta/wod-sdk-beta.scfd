using FluentValidation;

namespace WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

/// <summary>Validates a text a request sends to be stored.</summary>
public static class TextValidationExtensions
{
    /// <summary>Holds the code of <see cref="MustBeStorableText{T}"/>.</summary>
    public const string StorableTextCode = "StorableTextValidator";

    /// <summary>Holds the code of the library's own longest-text rule, which the trimmed one shares.</summary>
    public const string MaximumLengthCode = "MaximumLengthValidator";

    private const string StorableTextMessage = "Supply text without a NUL or an unpaired surrogate.";

    /// <summary>Refuses a text the store cannot hold; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the text.</param>
    public static IRuleBuilderOptions<T, string?> MustBeStorableText<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .Must(text => text is null || StorableText.IsStorable(text))
            .WithErrorCode(StorableTextCode)
            .WithMessage(StorableTextMessage);
    }

    /// <summary>Refuses a value whose texts the store cannot hold, such as an entry's key and value.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <typeparam name="TProperty">The value's type.</typeparam>
    /// <param name="rule">The rule over the value.</param>
    /// <param name="texts">Returns the value's texts.</param>
    public static IRuleBuilderOptions<T, TProperty> MustBeStorableText<T, TProperty>(
        this IRuleBuilder<T, TProperty> rule,
        Func<TProperty, IEnumerable<string?>> texts)
    {
        return rule
            .Must(value => texts(value).All(text => text is null || StorableText.IsStorable(text)))
            .WithErrorCode(StorableTextCode)
            .WithMessage(StorableTextMessage);
    }

    /// <summary>Requires a name a person gives: not blank, storable and within the limit once trimmed.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the name as sent.</param>
    /// <param name="maxLength">The longest trimmed name.</param>
    public static IRuleBuilderOptions<T, string?> MustBeName<T>(this IRuleBuilder<T, string?> rule, int maxLength)
    {
        return rule
            .NotEmpty()
            .MustFitTrimmed(maxLength)
            .MustBeStorableText();
    }

    /// <summary>Limits the length of a text that is stored trimmed; a null passes.</summary>
    /// <typeparam name="T">The type being validated.</typeparam>
    /// <param name="rule">The rule over the text as sent.</param>
    /// <param name="maxLength">The longest trimmed text.</param>
    public static IRuleBuilderOptions<T, string?> MustFitTrimmed<T>(this IRuleBuilder<T, string?> rule, int maxLength)
    {
        return rule
            .Must((_, text, context) =>
            {
                context.MessageFormatter.AppendArgument("MaxLength", maxLength);
                return text is null || text.AsSpan().Trim().Length <= maxLength;
            })
            .WithErrorCode(MaximumLengthCode)
            .WithMessage("Enter {MaxLength} characters or fewer.");
    }
}
