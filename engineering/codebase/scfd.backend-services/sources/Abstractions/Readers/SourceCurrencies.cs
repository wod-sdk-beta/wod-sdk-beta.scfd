using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

/// <summary>Reads the currency a source states.</summary>
public static partial class SourceCurrencies
{
    /// <summary>Reads an ISO currency code from a code or a sign, such as <c>usd</c>, <c>$</c>, <c>сум</c> or the conventional
    /// units <c>у.е.</c> (also <c>у. е.</c>, <c>уе</c>, <c>y.e.</c>, <c>ue</c>, <c>uye</c>), which Tashkent listings use for US
    /// dollars; a trailing dot is ignored.</summary>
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
