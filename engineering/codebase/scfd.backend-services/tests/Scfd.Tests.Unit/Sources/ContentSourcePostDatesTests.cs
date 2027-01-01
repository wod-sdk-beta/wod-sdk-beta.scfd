using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Unit.Sources;

/// <summary>Checks that post dates ask the host for zone data only where a date needs it.</summary>
public sealed class ContentSourcePostDatesTests
{
    [Fact]
    public void TypeInitializer_ShouldNotExist_SoAHostWithoutZoneDataFailsOnlyWhereADateNeedsTheZone()
    {
        typeof(ContentSourcePostDates).TypeInitializer.Should().BeNull();
    }
}
