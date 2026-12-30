using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Ranges;

namespace Be.Data.Tests.Unit;

/// <summary>Checks which positions of a range count as repeated.</summary>
public sealed class RangeIndexExtensionsTests
{
    [Fact]
    public void RepeatedIndices_ShouldFindNothing_WhenEveryKeyOccursOnce()
    {
        new[] { (0, "green"), (1, "black"), (2, "white") }.RepeatedIndices().Should().BeEmpty();
    }

    [Fact]
    public void RepeatedIndices_ShouldFindBothPositions_TheFirstIncluded_WhenAKeyOccursTwice()
    {
        new[] { (0, "green"), (1, "black"), (2, "green") }.RepeatedIndices().Should().BeEquivalentTo([0, 2]);
    }

    [Fact]
    public void RepeatedIndices_ShouldFindAllThreePositions_WhenAKeyOccursThreeTimes()
    {
        var items = new[] { (0, "green"), (1, "green"), (2, "black"), (3, "green") };

        items.RepeatedIndices().Should().BeEquivalentTo([0, 1, 3]);
    }

    [Fact]
    public void RepeatedIndices_ShouldCompareAStructKeyByValue_AndKeepThePositionsGiven()
    {
        var repeated = Guid.NewGuid();

        new[] { (4, repeated), (7, Guid.NewGuid()), (9, repeated) }.RepeatedIndices().Should().BeEquivalentTo([4, 9]);
    }

    [Fact]
    public void RepeatedIndices_ShouldCompareEveryPartOfATupleKey()
    {
        var items = new[]
        {
            (0, ("north", "tea")), (1, ("south", "tea")), (2, ("north", "milk")), (3, ("north", "tea")),
        };

        items.RepeatedIndices().Should().BeEquivalentTo([0, 3]);
    }

    [Fact]
    public void RepeatedIndices_ShouldFindNothing_WhenThereIsNoItem()
    {
        Array.Empty<(int, int)>().RepeatedIndices().Should().BeEmpty();
    }
}
