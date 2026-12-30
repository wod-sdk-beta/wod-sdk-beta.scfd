using WoD.Sdk.Beta.Be.Foundation.Localization;

namespace WoD.Sdk.Beta.Be.Testing.Texts;

/// <summary>Checks a declared text: present, within a maximum length and trimmed.</summary>
public static class TextChecks
{
    /// <summary>Checks a declared text.</summary>
    /// <param name="value">The text.</param>
    /// <param name="subject">What the text is, for the message, such as <c>publisher name</c>.</param>
    /// <param name="maxLength">The most characters the text may hold.</param>
    /// <returns>The failure; null when the text passes.</returns>
    public static string? FailureOf(
        string? value,
        string subject,
        int maxLength)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        if (string.IsNullOrWhiteSpace(value))
            return $"Supply the {subject}.";
        if (value.Length > maxLength)
            return $"Supply the {subject} within {maxLength} characters.";

        return value.AsSpan().Trim().Length == value.Length ? null : $"Supply the {subject} without leading or trailing whitespace.";
    }

    /// <summary>Checks a declared text in the default language and in each other language it has.</summary>
    /// <param name="value">The text.</param>
    /// <param name="subject">What the text is, for the message, such as <c>publisher name</c>.</param>
    /// <param name="maxLength">The most characters the text may hold in one language.</param>
    /// <returns>The first failure; null when the text passes.</returns>
    public static string? FailureOf(
        LocalizedText? value,
        string subject,
        int maxLength) =>
        FailureOf(value?.Text, subject, maxLength)
        ?? value!.Translations.Select(translation => FailureOf(translation.Value, $"{subject} ({translation.Key})", maxLength)).FirstOrDefault(failure => failure is not null);

    /// <summary>Checks that every text has each language, and no other.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <param name="languages">The languages beside the default one, such as <c>ru</c>.</param>
    /// <returns>One failure per missing or unknown language of a text.</returns>
    public static IReadOnlyList<string> Languages(IEnumerable<LocalizedText> texts, IReadOnlyCollection<string> languages)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(languages);

        return
        [
            .. from text in texts.Distinct()
               from language in languages.Union(text.Translations.Keys, StringComparer.Ordinal)
               where languages.Contains(language) != text.Translations.ContainsKey(language)
               select languages.Contains(language) ? $"Write '{text}' in '{language}'." : $"Remove the language '{language}' from '{text}'.",
        ];
    }
}
