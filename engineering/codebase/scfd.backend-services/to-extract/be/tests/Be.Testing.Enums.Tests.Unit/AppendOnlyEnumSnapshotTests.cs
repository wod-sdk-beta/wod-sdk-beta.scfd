using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Testing.Enums;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Pins how <see cref="AppendOnlyEnumSnapshot{TEnum}"/> compares member names with the snapshot lines.</summary>
public sealed class AppendOnlyEnumSnapshotTests
{
    private const string Hint = "Retire the member instead.";

    private enum FruitType
    {
        Apple,
        Banana,
        Cherry,
        Date,
    }

    [Fact]
    public void Compare_ShouldMatch_WhenEveryMemberIsListedOnce()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 0", "Banana = 1", "Cherry = 2", "Date = 3"]);

        result.IsMatch.Should().BeTrue();
        result.Removed.Should().BeEmpty();
        result.Unlisted.Should().BeEmpty();
        result.Duplicates.Should().BeEmpty();
        result.FailureMessage(Hint).Should().BeEmpty();
    }

    [Fact]
    public void Compare_ShouldReportRemoved_WhenAListedNameIsNoLongerAMember()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 0", "Banana = 1", "Cherry = 2", "Date = 3", "Elderberry"]);

        result.IsMatch.Should().BeFalse();
        result.Removed.Should().Equal("Elderberry");
        result.Unlisted.Should().BeEmpty();
    }

    [Fact]
    public void Compare_ShouldReportRemovedAndUnlisted_WhenAMemberIsRenamed()
    {
        // The snapshot still lists Blueberry, which the enum renamed to Banana.
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 0", "Blueberry", "Cherry = 2", "Date = 3"]);

        result.Removed.Should().Equal("Blueberry");
        result.Unlisted.Should().Equal("Banana = 1");
        result.Duplicates.Should().BeEmpty();
    }

    [Fact]
    public void Compare_ShouldReportUnlistedInDeclarationOrder_WhenMembersAreNotListed()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Cherry = 2"]);

        result.Unlisted.Should().Equal("Apple = 0", "Banana = 1", "Date = 3");
        result.Removed.Should().BeEmpty();
    }

    [Fact]
    public void Compare_ShouldIgnoreCommentsAndBlankLines_AndTrimEachName()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["# Append-only.", "", "Apple = 0", "   ", "  Banana = 1  ", "   # Elderberry", "Cherry = 2", "Date = 3", ""]);

        result.IsMatch.Should().BeTrue();
    }

    [Fact]
    public void Compare_ShouldCompareNamesCaseSensitively()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["apple = 0", "Banana = 1", "Cherry = 2", "Date = 3"]);

        result.Removed.Should().Equal("apple");
        result.Unlisted.Should().Equal("Apple = 0");
    }

    [Fact]
    public void Compare_ShouldReportADuplicateOnce_WhenANameIsListedMoreThanOnce()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 0", "Banana = 1", "Apple = 0", "Cherry = 2", "Date = 3", "Apple = 0"]);

        result.IsMatch.Should().BeFalse();
        result.Duplicates.Should().Equal("Apple");
        result.Removed.Should().BeEmpty();
        result.Unlisted.Should().BeEmpty();
    }

    [Fact]
    public void FailureMessage_ShouldHoldTheHintAndTheExactLinesToAppend()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 0", "Blueberry", "Apple = 0"]);

        var message = result.FailureMessage(Hint);
        var lines = message.Split(Environment.NewLine);

        message.Should().Contain("members are permanent: restore each").And.Contain("Listed more than once (1): Apple");
        lines.SkipWhile(line => !line.Contains("restore each", StringComparison.Ordinal)).Skip(1).Take(2).Should().Equal("Blueberry", Hint);
        lines.SkipWhile(line => !line.EndsWith("append these lines:", StringComparison.Ordinal)).Skip(1).Take(3).Should().Equal("Banana = 1", "Cherry = 2", "Date = 3");
    }

    [Fact]
    public void CompareFile_ShouldFailNamingTheFile_WhenTheFileIsMissing()
    {
        var compare = () => AppendOnlyEnumSnapshot<FruitType>.CompareFile(Path.Combine("Snapshots", "no-such-snapshot.txt"));

        compare.Should().Throw<FileNotFoundException>().WithMessage("*no-such-snapshot.txt' is missing from the test output directory*");
    }

    /// <summary>G3: swapping two members' values fails, naming each listed and current value.</summary>
    [Fact]
    public void Compare_ShouldReportChanged_WhenTwoMembersSwapValues()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple = 1", "Banana = 0", "Cherry = 2", "Date = 3"]);

        result.IsMatch.Should().BeFalse();
        result.Changed.Should().Equal("Apple = 1, now 0", "Banana = 0, now 1");
        result.FailureMessage().Should().Contain("another value").And.Contain("Apple = 1, now 0");
    }

    /// <summary>G3: a line that lists a member with no value fails as changed.</summary>
    [Fact]
    public void Compare_ShouldReportChanged_WhenALineListsNoValue()
    {
        var result = AppendOnlyEnumSnapshot<FruitType>.Compare(["Apple", "Banana = 1", "Cherry = 2", "Date = 3"]);

        result.Changed.Should().Equal("Apple = (no value), now 0");
    }
}
