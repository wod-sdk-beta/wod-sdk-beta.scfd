using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.Unit.Engine;

/// <summary>Checks the wait between a failing discovery's detail fetches and where it parks.</summary>
public sealed class DiscoveryBackoffTests
{
    [Fact]
    public void DetailRetryAfter_ShouldDoubleFromFiveMinutesUntilTheDiscoveryParks()
    {
        Enumerable.Range(1, PostgresDiscoveryRepository.DetailAttemptLimit - 1).Select(PostgresDiscoveryRepository.DetailRetryAfter)
            .Select(wait => wait.TotalMinutes).Should().Equal(5, 10, 20, 40, 80, 160, 320);
        PostgresDiscoveryRepository.DetailAttemptLimit.Should().Be(8, "the 8th failure in a row parks the discovery");
    }

    [Fact]
    public void DetailRetryAfter_ShouldCapTheWaitAt24Hours()
    {
        PostgresDiscoveryRepository.DetailRetryAfter(9).Should().Be(TimeSpan.FromMinutes(1280), "5 min × 2^8 is still under the cap");
        PostgresDiscoveryRepository.DetailRetryAfter(10).Should().Be(TimeSpan.FromHours(24), "5 min × 2^9 passes it");
        PostgresDiscoveryRepository.DetailRetryAfter(64).Should().Be(TimeSpan.FromHours(24));
        PostgresDiscoveryRepository.DetailRetryAfter(int.MaxValue).Should().Be(TimeSpan.FromHours(24), "the doubling stops at the cap");
    }

    [Fact]
    public void DetailRetryAfter_ShouldRefuseAnAttemptBelowOne() =>
        FluentActions.Invoking(() => PostgresDiscoveryRepository.DetailRetryAfter(0)).Should().Throw<ArgumentOutOfRangeException>();
}
