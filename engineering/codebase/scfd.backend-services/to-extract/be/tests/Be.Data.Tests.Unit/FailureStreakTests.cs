using AwesomeAssertions;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Be.Data.Tests.Unit;

/// <summary>Checks which failures of a streak are due to be logged and what a success ends.</summary>
public sealed class FailureStreakTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void ShouldWrite_ShouldBeTrueOnce_WhenTheSameFailureRepeats()
    {
        var streak = Streak();

        var written = Enumerable.Range(0, 10).Select(_ => streak.ShouldWrite("TimeoutException")).ToArray();

        written.Should().Equal(true, false, false, false, false, false, false, false, false, false);
        streak.FailureCount.Should().Be(10);
    }

    [Fact]
    public void ShouldWrite_ShouldBeTrueOncePerName_WhenNamesAlternate()
    {
        var streak = Streak();

        string[] names = ["TimeoutException", "PostgresException 53100", "TimeoutException", "PostgresException 53100"];

        names.Select(streak.ShouldWrite).Should().Equal(true, true, false, false);
    }

    [Fact]
    public void ShouldWrite_ShouldBeTrueAgain_WhenAMinuteHasPassed()
    {
        var streak = Streak();
        streak.ShouldWrite("TimeoutException");

        _time.Advance(TimeSpan.FromSeconds(59));
        streak.ShouldWrite("TimeoutException").Should().BeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));
        streak.ShouldWrite("TimeoutException").Should().BeTrue();
        _time.Advance(TimeSpan.FromSeconds(59));
        streak.ShouldWrite("TimeoutException").Should().BeFalse();
    }

    [Fact]
    public void End_ShouldHoldTheCountsAndTheDuration_AndStartANewStreak()
    {
        var streak = Streak();
        for (int pass = 0; pass < 5; pass++)
        {
            streak.ShouldWrite("TimeoutException");
            _time.Advance(TimeSpan.FromSeconds(2));
        }

        streak.End().Should().Be(new FailureRecoveryModel(5, 4, TimeSpan.FromSeconds(10)));

        streak.FailureCount.Should().Be(0);
        streak.End().Should().BeNull("the streak is over");
        streak.ShouldWrite("TimeoutException").Should().BeTrue("a failure after a success starts a new streak");
    }

    [Fact]
    public void End_ShouldBeNull_WhenNothingFailed()
    {
        Streak().End().Should().BeNull();
    }

    private FailureStreak Streak()
    {
        return new(new UtcClock(_time));
    }
}
