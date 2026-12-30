using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Errors;

/// <summary>Declares an error text in every language SCFD answers in.</summary>
/// <remarks>Described in <c>errors.md</c>.</remarks>
public static class ScfdErrorText
{
    /// <summary>Holds the form of a key: lowercase words by vector, joined by dots.</summary>
    public const string KeyPattern = @"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$";

    /// <summary>Declares a text; a language left out does not compile.</summary>
    /// <param name="key">The stable key, such as <c>runs.not_found</c>.</param>
    /// <param name="en">The English text, which logs, verbs and stored rows keep.</param>
    /// <param name="ru">The Russian text.</param>
    /// <param name="uz">The Uzbek text, in Latin script.</param>
    public static ErrorText Of(
        string key,
        string en,
        string ru,
        string uz) => new(key, en,
        new Dictionary<string, string>(ScfdLanguageConstants.Translated.Count, StringComparer.OrdinalIgnoreCase)
        {
            [ScfdLanguageConstants.Russian] = ru,
            [ScfdLanguageConstants.Uzbek] = uz,
        });
}
