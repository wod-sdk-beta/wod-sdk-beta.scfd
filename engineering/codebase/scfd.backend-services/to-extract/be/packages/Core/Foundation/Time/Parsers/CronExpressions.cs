using System.Diagnostics.CodeAnalysis;
using Cronos;

namespace WoD.Sdk.Beta.Be.Foundation.Time.Parsers;

/// <summary>Reads cron text that may be invalid.</summary>
public static class CronExpressions
{
    /// <summary>Reads a cron expression of five fields, or of six with seconds.</summary>
    /// <param name="text">The text, or null.</param>
    /// <param name="expression">The expression, when the text is one.</param>
    /// <returns>Whether the text is a cron expression.</returns>
    public static bool TryParse([NotNullWhen(true)] string? text, [NotNullWhen(true)] out CronExpression? expression)
    {
        expression = null;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        int fields = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        return CronExpression.TryParse(text.Trim(), fields == 6 ? CronFormat.IncludeSeconds : CronFormat.Standard, out expression);
    }
}
