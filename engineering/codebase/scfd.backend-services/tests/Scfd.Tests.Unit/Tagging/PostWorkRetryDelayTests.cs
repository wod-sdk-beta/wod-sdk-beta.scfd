using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>The wait before a failed queue row runs again.</summary>
public sealed class PostWorkRetryDelayTests
{
    [Theory]
    [InlineData(0, 15, 15)]
    [InlineData(1, 15, 15)]
    [InlineData(2, 15, 30)]
    [InlineData(95, 15, 1425)]
    [InlineData(96, 15, 1440)]
    [InlineData(97, 15, 1440)]
    [InlineData(288, 5, 1440)]
    [InlineData(1, 4320, 1440)]
    [InlineData(int.MaxValue, 4320, 1440)]
    public void ToRetryDelay_ShouldGrowPerAttemptAndStopAtADay(
        int attempts,
        int baseMinutes,
        int expectedMinutes)
    {
        PostgresPostWorkRepository.ToRetryDelay(attempts, TimeSpan.FromMinutes(baseMinutes)).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
    }
}
