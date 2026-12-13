using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Xunit.Sdk;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins the append-only marker fact of <see cref="AppendOnlyEnumConformance{TEnum}"/>.</summary>
public sealed class AppendOnlyEnumConformanceTests
{
    private enum UnmarkedSizeType
    {
        Small,
        Large,
    }

    [Fact]
    public void Enum_ShouldBeMarkedAppendOnly_ShouldFail_WhenTheEnumLacksTheMarker()
    {
        var conformance = new UnmarkedConformance();

        var check = conformance.Enum_ShouldBeMarkedAppendOnly;

        check.Should().Throw<XunitException>().WithMessage("Mark UnmarkedSizeType [AppendOnly]*");
    }

    // Not public, so xUnit does not run its inherited facts; the test above calls the marker fact alone.
    private sealed class UnmarkedConformance : AppendOnlyEnumConformance<UnmarkedSizeType>
    {
        protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
    }
}
