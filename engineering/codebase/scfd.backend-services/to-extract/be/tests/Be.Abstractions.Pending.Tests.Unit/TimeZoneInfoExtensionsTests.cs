using System.Globalization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Checks the instant of a local time on plain days and where the clocks skip or repeat it.</summary>
public sealed class TimeZoneInfoExtensionsTests
{
    [Theory]
    [InlineData("Asia/Tashkent", "2026-03-08T02:30:00", "2026-03-07T21:30:00Z")]
    [InlineData("America/New_York", "2026-03-08T01:59:00", "2026-03-08T06:59:00Z")]
    [InlineData("America/New_York", "2026-03-08T02:30:00", "2026-03-08T07:00:00Z")]
    [InlineData("America/New_York", "2026-03-08T03:00:00", "2026-03-08T07:00:00Z")]
    [InlineData("America/New_York", "2026-11-01T01:30:00", "2026-11-01T05:30:00Z")]
    [InlineData("America/New_York", "2026-11-01T02:00:00", "2026-11-01T07:00:00Z")]
    [InlineData("Europe/Dublin", "2026-10-25T01:30:00", "2026-10-25T00:30:00Z")]
    [InlineData("America/Santiago", "2026-09-06T00:00:00", "2026-09-06T04:00:00Z")]
    public void FirstInstantAt_ShouldTakeTheFirstOfTwo_AndTheEndOfAGap(
        string zone,
        string local,
        string expected)
    {
        DateTime time = DateTime.Parse(local, CultureInfo.InvariantCulture);

        DateTimeOffset instant = TimeZoneInfo.FindSystemTimeZoneById(zone).FirstInstantAt(time);

        instant.Should().Be(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture));
        instant.Offset.Should().Be(TimeSpan.Zero);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    public void FirstInstantAt_ShouldReadTheTimeInTheZone_WhateverItsKind(DateTimeKind kind)
    {
        var time = new DateTime(2026, 11, 1, 1, 30, 0, kind);

        TimeZoneInfo.FindSystemTimeZoneById("America/New_York").FirstInstantAt(time)
            .Should().Be(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero));
    }
}
