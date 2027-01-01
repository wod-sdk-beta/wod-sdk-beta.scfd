using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Testing.Errors;

namespace Be.Testing.Enums.Tests.Unit.Errors;

/// <summary>Runs the error text check on a sound set of texts and on a broken one.</summary>
public sealed class ErrorTextChecksTests
{
    private const string Pattern = "^[a-z_]+[.][a-z_]+$";

    private static readonly ErrorText[] Sound =
    [
        new("orders.not_found", "No order {id}."),
        new("orders.too_many", "Order at most {max} of {name}."),
    ];

    [Fact]
    public void Keys_ShouldFindNothing_WhenTheKeysAreSound()
    {
        ErrorTextChecks.Keys(Sound, Pattern).Should().BeEmpty();
    }

    [Fact]
    public void Keys_ShouldNameTheKey_WhenItRepeatsOrBreaksThePattern()
    {
        ErrorText[] texts = [Sound[0], new("orders.not_found", "Gone."), new("OrderGone", "Gone.")];

        ErrorTextChecks.Keys(texts, Pattern).Should().HaveCount(2)
            .And.Contain(failure => failure.Contains("orders.not_found")).And.Contain(failure => failure.Contains("OrderGone"));
    }
}
