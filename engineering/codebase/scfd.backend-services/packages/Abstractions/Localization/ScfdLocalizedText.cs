using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Localization;

/// <summary>Declares a text for people in every language SCFD answers in.</summary>
/// <remarks>Described in <c>localized-texts.md</c>.</remarks>
public static class ScfdLocalizedText
{
    /// <summary>Declares a text; a language left out does not compile.</summary>
    /// <param name="en">The English text, which stored rows and prompts keep.</param>
    /// <param name="ru">The Russian text.</param>
    /// <param name="uz">The Uzbek text, in Latin script.</param>
    public static LocalizedText Of(
        string en,
        string ru,
        string uz) => new(en,
        new Dictionary<string, string>(ScfdLanguageConstants.Translated.Count, StringComparer.Ordinal)
        {
            [ScfdLanguageConstants.Russian] = ru,
            [ScfdLanguageConstants.Uzbek] = uz,
        });
}
