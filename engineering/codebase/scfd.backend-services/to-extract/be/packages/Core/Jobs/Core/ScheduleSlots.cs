using Cronos;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Jobs.Core;

/// <summary>Finds when recurring work next falls due: by cron or by interval, in a time zone and a daily window.</summary>
public static class ScheduleSlots
{
    // Each try moves one window start ahead, so a cron time that no window ever holds gives up after a year.
    private const int MaxWindowStarts = 370;

    /// <summary>Finds the next slot of a cron expression.</summary>
    /// <param name="cron">The expression, read as wall time in <paramref name="zone"/>.</param>
    /// <param name="zone">The time zone of the expression and the window.</param>
    /// <param name="window">The daily window a slot must fall in, or null for the whole day.</param>
    /// <param name="after">The instant to look from.</param>
    /// <param name="inclusive">Whether <paramref name="after"/> itself may be the slot.</param>
    /// <returns>The slot, at offset zero; null when the expression has none.</returns>
    public static DateTimeOffset? Next(
        CronExpression cron,
        TimeZoneInfo zone,
        DailyWindow? window,
        DateTimeOffset after,
        bool inclusive)
    {
        ArgumentNullException.ThrowIfNull(cron);
        ArgumentNullException.ThrowIfNull(zone);

        return FitWindow(cron.GetNextOccurrence(after, zone, inclusive), zone, window,
            opensAt => cron.GetNextOccurrence(opensAt, zone, inclusive: true));
    }

    /// <summary>Finds the next slot of an interval, counted in elapsed time.</summary>
    /// <param name="every">The interval.</param>
    /// <param name="zone">The time zone of the window.</param>
    /// <param name="window">The daily window a slot must fall in, or null for the whole day.</param>
    /// <param name="after">The instant to count from.</param>
    /// <param name="inclusive">Whether <paramref name="after"/> itself may be the slot.</param>
    /// <returns>The slot, at offset zero: the interval's end, or the window's next start when it is closed then.</returns>
    public static DateTimeOffset? Next(
        TimeSpan every,
        TimeZoneInfo zone,
        DailyWindow? window,
        DateTimeOffset after,
        bool inclusive)
    {
        ArgumentNullException.ThrowIfNull(zone);

        return FitWindow(inclusive ? after : after + every, zone, window, opensAt => opensAt);
    }

    private static DateTimeOffset? FitWindow(
        DateTimeOffset? due,
        TimeZoneInfo zone,
        DailyWindow? window,
        Func<DateTimeOffset, DateTimeOffset?> firstFrom)
    {
        if (window is not { } daily)
            return due?.ToUniversalTime();

        for (int attempt = 0; attempt < MaxWindowStarts && due is { } slot; attempt++)
        {
            DateTime local = TimeZoneInfo.ConvertTime(slot, zone).DateTime;
            if (daily.Contains(TimeOnly.FromDateTime(local)))
                return slot.ToUniversalTime();

            due = firstFrom(NextStart(slot, local, daily.Start, zone));
        }

        return null;
    }

    private static DateTimeOffset NextStart(
        DateTimeOffset slot,
        DateTime local,
        TimeOnly start,
        TimeZoneInfo zone)
    {
        DateTime next = local.Date.Add(start.ToTimeSpan());
        if (next <= local)
            next = next.AddDays(1);

        DateTimeOffset opensAt = zone.FirstInstantAt(next);

        // In an hour the clocks repeat, the first of two starts may be past: the second is as far ahead as the clocks show.
        return opensAt > slot ? opensAt : slot + (next - local);
    }
}
