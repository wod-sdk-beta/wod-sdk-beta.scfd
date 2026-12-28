using System.Globalization;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Words the spend guard's reading for SCFD's operators.</summary>
public static class BudgetReadingExtensions
{
    /// <summary>Words the refusal of a call made while the state is <see cref="BudgetStatus.Hard"/>.</summary>
    /// <param name="reading">The reading that refuses the call.</param>
    /// <returns>A sentence naming the spend, the limit and the setting to raise.</returns>
    public static string RefusalMessage(this BudgetReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        return reading.HasReadFailed
            ? "The AI spend could not be read from the inference log, so model calls are held back; check the AI module's database."
            : string.Create(CultureInfo.InvariantCulture,
                $"The AI spend limit for this window is reached ({reading.SpentUsd} of {reading.LimitUsd ?? 0m} USD); raise {ProcessingBudgetConstants.SectionName}:LimitUsd or wait for the next window.");
    }
}
