using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Testing.Errors;

/// <summary>Checks the error texts a package declares.</summary>
public static class ErrorTextChecks
{
    /// <summary>Checks that no key is declared twice and that every key has the package's form.</summary>
    /// <param name="texts">The declared texts.</param>
    /// <param name="pattern">The regular expression a key follows.</param>
    /// <returns>One failure per repeated or malformed key.</returns>
    public static IReadOnlyList<string> Keys(IReadOnlyCollection<ErrorText> texts, string pattern)
    {
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentException.ThrowIfNullOrWhiteSpace(pattern);

        return
        [
            .. texts.GroupBy(text => text.Key, StringComparer.OrdinalIgnoreCase).Where(same => same.Count() > 1)
                .Select(same => $"Declare the key '{same.Key}' once: {same.Count()} texts hold it."),
            .. texts.Where(text => !Regex.IsMatch(text.Key, pattern, RegexOptions.CultureInvariant))
                .Select(text => $"Rename the key '{text.Key}': it does not match {pattern}."),
        ];
    }
}
