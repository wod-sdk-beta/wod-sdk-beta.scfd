using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Text;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the length cut: it never leaves half of a surrogate pair.</summary>
public sealed class TextExtensionsTests
{
    [Fact]
    public void Cut_ShouldDropTheWholePair_WhenTheCutWouldSplitASurrogatePair()
    {
        // "ab" and one character outside the basic plane: four UTF-16 characters.
        TextExtensions.Cut("ab\U0001F600", 3).Should().Be("ab");
        TextExtensions.Cut("ab\U0001F600cd", 4).Should().Be("ab\U0001F600");
        TextExtensions.Cut("\U0001F600", 1).Should().BeEmpty();
    }

    [Theory]
    [InlineData("abc", 3)]
    [InlineData("abc", 10)]
    [InlineData("ab\U0001F600", 4)]
    public void Cut_ShouldReturnTheValue_WhenItAlreadyFits(string value, int maxLength)
    {
        TextExtensions.Cut(value, maxLength).Should().BeSameAs(value);
    }

    [Theory]
    [InlineData("abcdef", 3, "abc")]
    [InlineData("abc", 0, "")]
    [InlineData("", 0, "")]
    [InlineData("", 5, "")]
    public void Cut_ShouldKeepTheFirstCharacters(
        string value,
        int maxLength,
        string expected)
    {
        TextExtensions.Cut(value, maxLength).Should().Be(expected);
    }

    [Fact]
    public void Cut_ShouldThrow_WhenTheLengthIsNegative()
    {
        FluentActions.Invoking(() => TextExtensions.Cut("abc", -1)).Should().Throw<ArgumentOutOfRangeException>();
    }
}
