using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Testing.Time;

namespace Be.Testing.Enums.Tests.Unit.Time;

/// <summary>Checks the machine's clock a test reads when it sets no time of its own.</summary>
public sealed class SystemUtcClockTests
{
    [Fact]
    public void UtcNow_ShouldBeTheMachinesTime_AtOffsetZeroInWholeMicroseconds()
    {
        var before = TimeProvider.System.GetUtcNow();
        var now = SystemUtcClock.Instance.UtcNow;
        var after = TimeProvider.System.GetUtcNow();

        now.Offset.Should().Be(TimeSpan.Zero);
        (now.Ticks % TimeSpan.TicksPerMicrosecond).Should().Be(0);
        now.Should().BeOnOrAfter(before.AddMicroseconds(-1)).And.BeOnOrBefore(after);
    }

    [Fact]
    public void GetElapsedTime_ShouldMeasureFromATimestamp()
    {
        SystemUtcClock.Instance.GetElapsedTime(SystemUtcClock.Instance.GetTimestamp()).Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
    }
}
