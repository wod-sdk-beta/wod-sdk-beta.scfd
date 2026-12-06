using Cronos;
using WoW.Two.Sdk.Beta.Be.Foundation.Time.Parsers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Reads the cron expressions of pipeline schedules through the SDK parser: five fields, or six with seconds.</summary>
internal static class ScheduleCron
{
    private static readonly ICronExpressionParser Parser = new CronExpressionParser();

    /// <summary>Parses a cron expression the way the scheduler does; an expression invalid for its field count throws the format exception of
    /// the cron library.</summary>
    /// <param name="expression">The five- or six-field cron expression.</param>
    /// <returns>The parsed expression.</returns>
    internal static CronExpression Parse(string expression) => Parser.Parse(expression.Trim());

    /// <summary>Reports whether the scheduler can read a cron expression.</summary>
    /// <param name="expression">The cron expression, or null.</param>
    /// <returns>Whether the expression parses.</returns>
    internal static bool CanParse(string? expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return false;

        try
        {
            Parse(expression);
            return true;
        }
        catch (CronFormatException)
        {
            return false;
        }
    }
}
