using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Declares a sentence of the collection library and its sources in every language they speak.</summary>
public static class CollectionText
{
    /// <summary>Declares a sentence; a language left out does not compile.</summary>
    /// <param name="key">The stable key, such as <c>fetches.host_paused</c>.</param>
    /// <param name="en">The English text, which logs and stores keep.</param>
    /// <param name="ru">The Russian text.</param>
    /// <param name="uz">The Uzbek text, in Latin script.</param>
    public static ErrorText Of(
        string key,
        string en,
        string ru,
        string uz) =>
        new(key, en, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["ru"] = ru, ["uz"] = uz });
}
