using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace WoD.Sdk.Beta.Be.Foundation.Errors;

/// <summary>Represents a sentence that is kept: its text as written, and what says it again in another language.</summary>
/// <remarks>Its JSON is the text alone. Described in <c>errors.md</c>.</remarks>
[JsonConverter(typeof(LocalizableTextJsonConverter))]
public sealed class LocalizableText : IEquatable<LocalizableText>
{
    private static readonly IReadOnlyDictionary<string, object?> NoArguments = new Dictionary<string, object?>(0).AsReadOnly();

    /// <summary>Creates a sentence no declaration stands behind, such as a provider's.</summary>
    /// <param name="text">The text.</param>
    public LocalizableText(string text)
        : this(text, null, null)
    {
    }

    /// <summary>Creates a sentence from its declaration's key, as a store kept it.</summary>
    /// <param name="text">The text.</param>
    /// <param name="key">The key of its <see cref="ErrorText"/>, or null when it has none.</param>
    /// <param name="arguments">The arguments by name; one of them may be a sentence itself.</param>
    public LocalizableText(
        string text,
        string? key,
        IReadOnlyDictionary<string, object?>? arguments)
    {
        ArgumentNullException.ThrowIfNull(text);

        Text = text;
        Key = key;
        Arguments = arguments ?? NoArguments;
    }

    /// <summary>Gets the text as it was written.</summary>
    public string Text { get; }

    /// <summary>Gets the key of the <see cref="ErrorText"/> it was built from, or null for a text from outside.</summary>
    public string? Key { get; }

    /// <summary>Gets the arguments by name; empty when the text takes none.</summary>
    public IReadOnlyDictionary<string, object?> Arguments { get; }

    /// <summary>Returns the sentence of an error, with its key when it was built from a declared text.</summary>
    /// <param name="error">The error.</param>
    public static LocalizableText Of(AppError error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return error.MessageKey() is not { } key ? new(error.Message) : new(error.Message, key,
            error.Metadata!.Where(entry => !ErrorText.IsReserved(entry.Key)).ToDictionary(StringComparer.Ordinal));
    }

    /// <summary>Takes a text from outside, which has no key.</summary>
    /// <param name="text">The text, or null for none.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator LocalizableText?(string? text) => text is null ? null : new(text);

    /// <summary>Returns the text as it was written.</summary>
    public override string ToString() => Text;

    /// <inheritdoc />
    /// <remarks>The same declaration and text mean the same arguments.</remarks>
    public bool Equals(LocalizableText? other) => other is not null
        && string.Equals(Text, other.Text, StringComparison.Ordinal) && string.Equals(Key, other.Key, StringComparison.Ordinal);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as LocalizableText);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Text, Key);
}
