using System.Globalization;
using AwesomeAssertions;
using Cronos;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using WoD.Sdk.Beta.Be.Jobs.Core;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the next slot of an interval and of a cron expression, in a window and across clock changes.</summary>
/// <remarks>New York skips 02:00-03:00 on 2026-03-08 (at 07:00Z) and repeats 01:00-02:00 on 2026-11-01 (06:00Z).</remarks>
public sealed class ScheduleSlotsTests
{
    private static readonly TimeZoneInfo NewYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
    private static readonly TimeSpan TwentyMinutes = TimeSpan.FromMinutes(20);

    [Fact]
    public void Interval_ShouldGiveTheInstantItself_OnlyWhenInclusive()
    {
        DateTimeOffset now = At("2026-10-27T10:03:00Z");

        ScheduleSlots.Next(TwentyMinutes, NewYork, null, now, inclusive: true).Should().Be(now);
        ScheduleSlots.Next(TwentyMinutes, NewYork, null, now, inclusive: false).Should().Be(now.AddMinutes(20));
    }

    [Theory]
    [InlineData("09:00", "18:00", "2026-10-27T21:20:00Z", "2026-10-27T21:40:00Z")] // 17:20, ends inside
    [InlineData("09:00", "18:00", "2026-10-27T21:40:00Z", "2026-10-28T13:00:00Z")] // 17:40, ends as the window closes
    [InlineData("09:00", "18:00", "2026-10-27T21:50:00Z", "2026-10-28T13:00:00Z")] // 17:50, ends after it closed
    [InlineData("09:00", "18:00", "2026-03-07T22:50:00Z", "2026-03-08T13:00:00Z")] // the night between is an hour short
    [InlineData("09:00", "18:00", "2026-10-31T21:50:00Z", "2026-11-01T14:00:00Z")] // the night between is an hour long
    [InlineData("22:00", "06:00", "2026-10-28T03:50:00Z", "2026-10-28T04:10:00Z")] // 23:50, midnight is inside
    [InlineData("22:00", "06:00", "2026-10-28T09:50:00Z", "2026-10-29T02:00:00Z")] // 05:50, crosses the morning end
    [InlineData("00:00", "00:00", "2026-10-28T03:50:00Z", "2026-10-28T04:10:00Z")] // the whole day
    public void Interval_ShouldWaitForTheNextStart_WhenItCrossesTheWindowsEnd(
        string start,
        string end,
        string after,
        string expected)
    {
        ScheduleSlots.Next(TwentyMinutes, NewYork, Window(start, end), At(after), inclusive: false).Should().Be(At(expected));
    }

    [Theory]
    [InlineData("02:30", "04:00", "2026-03-08T05:00:00Z", "2026-03-08T07:00:00Z")] // the start is skipped: the gap's end
    [InlineData("02:15", "02:45", "2026-03-08T05:00:00Z", "2026-03-09T06:15:00Z")] // the whole window is skipped: the next day
    [InlineData("01:30", "04:00", "2026-11-01T04:50:00Z", "2026-11-01T05:30:00Z")] // the start comes twice: the first
    [InlineData("01:30", "04:00", "2026-11-01T06:10:00Z", "2026-11-01T06:30:00Z")] // the first is past: the second
    [InlineData("01:00", "01:30", "2026-11-01T06:10:00Z", "2026-11-01T06:10:00Z")] // the repeated hour is inside again
    public void Window_ShouldOpenOnce_WhereTheClocksSkipOrRepeatItsStart(
        string start,
        string end,
        string after,
        string expected)
    {
        ScheduleSlots.Next(TwentyMinutes, NewYork, Window(start, end), At(after), inclusive: true).Should().Be(At(expected));
    }

    [Fact]
    public void Interval_ShouldCountElapsedTime_ThroughARepeatedHour()
    {
        var slots = new List<DateTimeOffset> { At("2026-11-01T05:20:00Z") };
        while (slots.Count < 5)
            slots.Add(ScheduleSlots.Next(TwentyMinutes, NewYork, Window("01:00", "02:00"), slots[^1], inclusive: false)!.Value);

        slots.Should().Equal(At("2026-11-01T05:20:00Z"), At("2026-11-01T05:40:00Z"), At("2026-11-01T06:00:00Z"),
            At("2026-11-01T06:20:00Z"), At("2026-11-01T06:40:00Z"));
    }

    [Theory]
    [InlineData("30 2 * * *", "2026-03-08T05:00:00Z", "2026-03-08T07:00:00Z")] // skipped: the gap's end
    [InlineData("30 2 * * *", "2026-03-08T07:00:00Z", "2026-03-09T06:30:00Z")]
    [InlineData("30 1 * * *", "2026-11-01T04:00:00Z", "2026-11-01T05:30:00Z")] // comes twice: the first only
    [InlineData("30 1 * * *", "2026-11-01T05:30:00Z", "2026-11-02T06:30:00Z")]
    [InlineData("*/30 * * * *", "2026-11-01T05:30:00Z", "2026-11-01T06:00:00Z")] // a repeating expression goes on
    public void Cron_ShouldReadWallTime_AcrossAClockChange(
        string cron,
        string after,
        string expected)
    {
        DateTimeOffset? next = ScheduleSlots.Next(Cron(cron), NewYork, null, At(after), inclusive: false);

        next.Should().Be(At(expected));
        next!.Value.Offset.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData("0 3,12 * * *", "09:00", "18:00", "2026-10-27T05:00:00Z", "2026-10-27T16:00:00Z")] // 03:00 is closed, 12:00 open
    [InlineData("0 * * * *", "09:00", "18:00", "2026-10-27T21:30:00Z", "2026-10-28T13:00:00Z")] // 18:00 is closed, 09:00 open
    [InlineData("15 * * * *", "02:30", "04:00", "2026-03-08T05:00:00Z", "2026-03-08T07:15:00Z")] // opens at the gap's end
    [InlineData("45 1 * * *", "01:30", "04:00", "2026-11-01T04:50:00Z", "2026-11-01T05:45:00Z")] // the first of two
    public void Cron_ShouldSkipTheTimesOutsideTheWindow(
        string cron,
        string start,
        string end,
        string after,
        string expected)
    {
        ScheduleSlots.Next(Cron(cron), NewYork, Window(start, end), At(after), inclusive: false).Should().Be(At(expected));
    }

    [Theory]
    [InlineData("0 3 * * *")]
    [InlineData("0 12 31 2 *")]
    public void Cron_ShouldGiveNone_WhenNoTimeFallsInTheWindow(string cron)
    {
        ScheduleSlots.Next(Cron(cron), NewYork, Window("09:00", "18:00"), At("2026-10-27T05:00:00Z"), inclusive: true).Should().BeNull();
    }

    [Theory]
    [InlineData("0 9 * * *", true)]
    [InlineData("  0 9 * * * ", true)]
    [InlineData("*/10 * * * * *", true)]
    [InlineData("0 9 * *", false)]
    [InlineData("61 9 * * *", false)]
    [InlineData("0 9 * * * * *", false)]
    [InlineData(" ", false)]
    [InlineData(null, false)]
    public void TryParse_ShouldReadWhatTheCronParserReads(string? text, bool expected)
    {
        CronExpressions.TryParse(text, out CronExpression? expression).Should().Be(expected);

        (expression is not null).Should().Be(expected);
        if (expected)
            expression.Should().Be(new CronExpressionParser().Parse(text!.Trim()));
        else
            new Action(() => new CronExpressionParser().Parse(text!)).Should().Throw<Exception>();
    }

    private static CronExpression Cron(string text)
    {
        return new CronExpressionParser().Parse(text);
    }

    private static DailyWindow Window(string start, string end)
    {
        return new(
            TimeOnly.Parse(start, CultureInfo.InvariantCulture),
            TimeOnly.Parse(end, CultureInfo.InvariantCulture));
    }

    private static DateTimeOffset At(string instant)
    {
        return DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture);
    }
}
