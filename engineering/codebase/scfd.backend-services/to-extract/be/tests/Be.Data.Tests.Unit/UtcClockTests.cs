using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace Be.Data.Tests.Unit;

/// <summary>Checks the UTC clock over a fake provider and its registration.</summary>
public sealed class UtcClockTests
{
    private static readonly DateTimeOffset Microsecond = new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero).AddMicroseconds(1);

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(9)]
    public void UtcNow_ShouldCutToWholeMicroseconds_WithoutRoundingUp(int ticksBelowAMicrosecond)
    {
        var clock = new UtcClock(new FakeTimeProvider(Microsecond.AddTicks(ticksBelowAMicrosecond)));

        clock.UtcNow.UtcTicks.Should().Be(Microsecond.UtcTicks);
    }

    [Fact]
    public void UtcNow_ShouldBeAtOffsetZero_WhenTheProviderAnswersAtAnotherOffset()
    {
        var local = Microsecond.ToOffset(TimeSpan.FromHours(5));

        var now = new UtcClock(new FakeTimeProvider(local)).UtcNow;

        now.Offset.Should().Be(TimeSpan.Zero);
        now.UtcTicks.Should().Be(Microsecond.UtcTicks);
    }

    [Fact]
    public void GetElapsedTime_ShouldMeasureOnTheProvidersTimestamps()
    {
        var time = new CorrectedTimeProvider();
        var clock = new UtcClock(time);
        var started = clock.GetTimestamp();

        time.Timestamp += 90 * time.TimestampFrequency;
        time.Now -= TimeSpan.FromHours(5);

        clock.GetElapsedTime(started).Should().Be(TimeSpan.FromSeconds(90), "a corrected wall clock moves no measurement");
    }

    [Fact]
    public void AddUtcClock_ShouldKeepAnEarlierRegistration()
    {
        var earlier = new UtcClock(new FakeTimeProvider(Microsecond));
        using var services = new ServiceCollection().AddSingleton<IUtcClock>(earlier).AddUtcClock().BuildServiceProvider();

        services.GetServices<IUtcClock>().Should().ContainSingle().Which.Should().BeSameAs(earlier);
    }

    [Fact]
    public void AddUtcClock_ShouldReadTheRegisteredTimeProvider_EvenWhenItIsRegisteredLater()
    {
        using var services = new ServiceCollection()
            .AddUtcClock()
            .AddSingleton<TimeProvider>(new FakeTimeProvider(Microsecond))
            .BuildServiceProvider();

        services.GetRequiredService<IUtcClock>().UtcNow.Should().Be(Microsecond);
    }

    /// <summary>A provider whose wall time and timestamps move apart, as they do when the system clock is corrected.</summary>
    private sealed class CorrectedTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Microsecond;

        public long Timestamp { get; set; }

        public override long TimestampFrequency => 1_000;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }

        public override long GetTimestamp()
        {
            return Timestamp;
        }
    }
}
