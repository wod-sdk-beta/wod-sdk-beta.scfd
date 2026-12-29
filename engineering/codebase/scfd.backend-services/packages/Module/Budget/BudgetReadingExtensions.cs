using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Words the spend guard's reading for SCFD's operators.</summary>
public static class BudgetReadingExtensions
{
    /// <summary>Builds the refusal of a call made while the state is <see cref="BudgetStatus.Hard"/>.</summary>
    /// <param name="reading">The reading that refuses the call.</param>
    /// <returns>A conflict naming the spend, the limit and the setting to raise.</returns>
    public static AppError Refusal(this BudgetReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);

        return reading.HasReadFailed
            ? BudgetTexts.SpendUnread.ToError(AppErrorType.Conflict)
            : BudgetTexts.LimitReached.ToError(AppErrorType.Conflict, [("spentUsd", reading.SpentUsd), ("limitUsd", reading.LimitUsd ?? 0m)]);
    }
}
