using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using WoD.Sdk.Beta.Be.Jobs.Core;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Computes the future slots of a pipeline's schedule row.</summary>
internal static class ScheduleCalculator
{
    private static readonly ICronExpressionParser CronParser = new CronExpressionParser();

    internal static DateTimeOffset? Next(
        ScheduleModel schedule,
        DateTimeOffset after,
        bool first = false)
    {
        if (!schedule.IsEnabled || schedule.ModeType == ScheduleModeType.Manual)
            return null;

        TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(schedule.TimeZone);
        if (schedule.Stage?.StartsOn is { } startsOn
            && DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime) < startsOn)
        {
            after = zone.FirstInstantAt(startsOn.ToDateTime(TimeOnly.MinValue));
            first = true;
        }

        DailyWindow? window = schedule.Window is { } daily ? new DailyWindow(daily.Start, daily.End) : null;
        if (schedule.ModeType != ScheduleModeType.Cron)
            return ScheduleSlots.Next(schedule.Every ?? TimeSpan.FromHours(1), zone, window, after, inclusive: first);

        string expression = schedule.Cron ?? throw new ArgumentException("A cron expression is required.");
        return ScheduleSlots.Next(CronParser.Parse(expression.Trim()), zone, window, after, inclusive: first);
    }
}
