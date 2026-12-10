using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

/// <summary>Reads the currency a source states.</summary>
public static partial class SourceCurrencies
{
    /// <summary>Reads an ISO currency code from a code or a sign, such as <c>usd</c>, <c>$</c> or <c>сум</c>.</summary>
    /// <param name="raw">The native currency.</param>
    /// <returns>The code, or null when unknown.</returns>
    public static string? Read(string? raw)
    {
        string key = SourceLabels.Key(raw).TrimEnd('.');

        return key switch
        {
            "usd" or "$" => "USD",
            "uzs" or "so'm" or "som" or "сум" or "сўм" => "UZS",
            "eur" or "€" => "EUR",
            "rub" or "₽" => "RUB",
            "kzt" or "₸" => "KZT",
            _ => ConventionalUnits().IsMatch(key) ? "USD" : null,
        };
    }

    [GeneratedRegex(@"^(?:[уyu]\.?\s?[еe]|uye)$", RegexOptions.CultureInvariant)]
    private static partial Regex ConventionalUnits();
}
