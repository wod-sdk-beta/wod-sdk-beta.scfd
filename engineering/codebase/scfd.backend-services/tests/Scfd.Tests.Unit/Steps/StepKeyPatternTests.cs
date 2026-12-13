using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Tests the step key pattern.</summary>
public sealed class StepKeyPatternTests
{
    /// <summary>A lowercase key of letters, digits and hyphens matches.</summary>
    [Theory]
    [InlineData("collect")]
    [InlineData("post-tags")]
    public void KeyPattern_ShouldAccept_ALowercaseKey(string key)
    {
        Regex.IsMatch(key, StepConstants.KeyPattern).Should().BeTrue();
    }

    /// <summary>G5: a key with a trailing newline does not match.</summary>
    [Fact]
    public void KeyPattern_ShouldRefuse_AKeyWithATrailingNewline()
    {
        Regex.IsMatch("collect\n", StepConstants.KeyPattern).Should().BeFalse();
    }
}
