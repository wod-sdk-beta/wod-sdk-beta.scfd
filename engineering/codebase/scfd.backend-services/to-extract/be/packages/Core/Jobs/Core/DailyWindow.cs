namespace WoD.Sdk.Beta.Be.Jobs.Core;

/// <summary>Represents the part of each local day in which recurring work may start.</summary>
/// <param name="Start">The local time the window opens.</param>
/// <param name="End">The local time it closes, itself outside; before the start when the window wraps midnight.</param>
/// <remarks>A window that opens and closes at the same time holds the whole day.</remarks>
public readonly record struct DailyWindow(TimeOnly Start, TimeOnly End)
{
    /// <summary>Gets whether the window is open at a local time.</summary>
    /// <param name="time">The local time.</param>
    /// <returns>True from the start up to, not including, the end.</returns>
    public bool Contains(TimeOnly time)
    {
        return Start == End || time.IsBetween(Start, End);
    }
}
