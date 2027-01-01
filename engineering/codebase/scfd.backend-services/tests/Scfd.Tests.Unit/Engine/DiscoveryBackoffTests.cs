using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.Unit.Engine;

/// <summary>Checks the wait between a failing discovery's detail fetches and where it parks.</summary>
public sealed class DiscoveryBackoffTests
{
    [Fact]
    public void ToDetailRetryDelay_ShouldDoubleFromFiveMinutesUntilTheDiscoveryParks()
    {
        Enumerable.Range(1, PostgresDiscoveryRepository.DetailAttemptLimit - 1).Select(PostgresDiscoveryRepository.ToDetailRetryDelay)
            .Select(wait => wait.TotalMinutes).Should().Equal(5, 10, 20, 40, 80, 160, 320);
        PostgresDiscoveryRepository.DetailAttemptLimit.Should().Be(8, "the 8th failure in a row parks the discovery");
    }

    [Fact]
    public void ToDetailRetryDelay_ShouldCapTheWaitAt24Hours()
    {
        PostgresDiscoveryRepository.ToDetailRetryDelay(9).Should().Be(TimeSpan.FromMinutes(1280), "5 min × 2^8 is still under the cap");
        PostgresDiscoveryRepository.ToDetailRetryDelay(10).Should().Be(TimeSpan.FromHours(24), "5 min × 2^9 passes it");
        PostgresDiscoveryRepository.ToDetailRetryDelay(64).Should().Be(TimeSpan.FromHours(24));
        PostgresDiscoveryRepository.ToDetailRetryDelay(int.MaxValue).Should().Be(TimeSpan.FromHours(24), "the doubling stops at the cap");
    }

    [Fact]
    public void ToDetailRetryDelay_ShouldRefuseAnAttemptBelowOne()
    {
        FluentActions.Invoking(() => PostgresDiscoveryRepository.ToDetailRetryDelay(0)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
