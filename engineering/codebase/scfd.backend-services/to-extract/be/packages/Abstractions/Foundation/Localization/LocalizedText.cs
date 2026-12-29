using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Foundation.Localization;

/// <summary>Represents a text a person reads: its default text and its text in other languages.</summary>
/// <remarks>Described in <c>localized-texts.md</c>.</remarks>
[JsonConverter(typeof(LocalizedTextJsonConverter))]
public sealed partial class LocalizedText : IEquatable<LocalizedText>
{
    /// <summary>Holds the form of a language: its code and, where they matter, its script and region.</summary>
    public const string LanguagePattern = @"^[a-z]{2,3}(-[A-Z][a-z]{3})?(-[A-Z]{2})?\z";

    private static readonly IReadOnlyDictionary<string, string> NoTranslations = new Dictionary<string, string>().AsReadOnly();

    /// <summary>Creates a text that exists in the default language only.</summary>
    /// <param name="text">The default text.</param>
    public LocalizedText(string text)
        : this(text, NoTranslations)
    {
    }

    /// <summary>Creates a text with its translations.</summary>
    /// <param name="text">The default text.</param>
    /// <param name="translations">The text by language, such as <c>ru</c> or <c>uz-Cyrl</c>.</param>
    /// <exception cref="ArgumentException">A language is malformed, or its text is blank.</exception>
    public LocalizedText(string text, IReadOnlyDictionary<string, string> translations)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(translations);

        foreach (var (language, translation) in translations)
        {
            if (!LanguageForm().IsMatch(language))
                throw new ArgumentException($"'{language}' is no language: write it as 'ru' or 'uz-Cyrl'.", nameof(translations));
            if (string.IsNullOrWhiteSpace(translation))
                throw new ArgumentException($"The text '{text}' is blank in '{language}'.", nameof(translations));
        }

        Text = text;
        Translations = translations;
    }

    /// <summary>Gets the default text, which logs, stored rows and prompts keep.</summary>
    public string Text { get; }

    /// <summary>Gets the text by language.</summary>
    public IReadOnlyDictionary<string, string> Translations { get; }

    /// <summary>Converts a plain text into one without translations.</summary>
    /// <param name="text">The default text.</param>
    [return: NotNullIfNotNull(nameof(text))]
    public static implicit operator LocalizedText?(string? text) => text is null ? null : new LocalizedText(text);

    /// <summary>Returns the text of a reader: the nearest language of the culture, else the default text.</summary>
    /// <param name="culture">The reader's culture, or null for the default language.</param>
    public string In(CultureInfo? culture)
    {
        for (var candidate = culture; candidate is { Name.Length: > 0 }; candidate = candidate.Parent)
        {
            if (Translations.TryGetValue(candidate.Name, out var translation))
                return translation;
        }

        return Text;
    }

    /// <inheritdoc />
    public bool Equals(LocalizedText? other) =>
        other is not null
        && Text == other.Text
        && Translations.Count == other.Translations.Count
        && Translations.All(translation => other.Translations.TryGetValue(translation.Key, out var text) && text == translation.Value);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as LocalizedText);

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Text);

    /// <summary>Returns the default text.</summary>
    public override string ToString() => Text;

    [GeneratedRegex(LanguagePattern, RegexOptions.CultureInvariant)]
    private static partial Regex LanguageForm();
}
