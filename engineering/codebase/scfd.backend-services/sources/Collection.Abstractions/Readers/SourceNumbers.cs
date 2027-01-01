using System.Globalization;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

/// <summary>Reads the numbers a source writes as text.</summary>
public static class SourceNumbers
{
    /// <summary>Reads a positive number of digits with a decimal point or comma.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The number; null for zero, a sign, grouping or anything else.</returns>
    public static decimal? PositiveDecimal(string? text)
    {
        return decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number)
            && number > 0 ? number : null;
    }

    /// <summary>Reads a whole number, padded or signed.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The number; null for grouping, a fraction or anything else.</returns>
    public static int? WholeNumber(string? text)
    {
        return int.TryParse(text?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) ? number : null;
    }
}
