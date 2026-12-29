using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Unit.Store;

/// <summary>Checks what a stored sentence keeps to be said again, and that no stored row fails its reader.</summary>
public sealed class StoredSentenceTests
{
    private readonly ErrorText _limit = Declare("shop.limit", "Take at most {max} of '{name}'.");
    private readonly ErrorText _refused = Declare("shop.refused", "Refused: {reason}");
    private readonly ErrorText _closed = Declare("shop.closed", "closed");

    [Fact]
    public void Columns_ShouldKeepTheKeyAndTheArguments_WhenTheTextIsDeclared()
    {
        StoredSentence.Columns(_limit.ToText([("max", 3), ("name", "tea")])).Should().Be(("shop.limit", """{"max":3,"name":"tea"}"""));
        StoredSentence.Columns(_closed.ToText()).Should().Be(("shop.closed", null));
    }

    [Fact]
    public void Columns_ShouldBeEmpty_WhenNoDeclarationStandsBehindTheText()
    {
        StoredSentence.Columns(null).Should().Be((null, null));
        StoredSentence.Columns("Provider said no.").Should().Be((null, null));
    }

    [Fact]
    public void Columns_ShouldBeEmpty_WhenTheArgumentsAreLongerThanTheBound()
    {
        (string? key, string? arguments) = StoredSentence.Columns(_limit.ToText([("max", 3), ("name", new string('a', StoredSentence.MaxArgumentsLength))]));

        key.Should().BeNull("a key without its arguments would say half a sentence");
        arguments.Should().BeNull();
    }

    [Fact]
    public void Columns_ShouldDropTheCharacterPostgresRefuses()
    {
        StoredSentence.Columns(_limit.ToText([("max", 3), ("name", "te\0a")])).Arguments.Should().NotBeNull().And.NotContain("u0000");
    }

    [Fact]
    public void Read_ShouldReturnTheArgumentsAsTheyWere_SoAPluralFormCanCount()
    {
        var read = Stored(_limit.ToText([("max", 21), ("name", null)]));

        read.Should().Be(_limit.ToText([("max", 21), ("name", null)]));
        read.Arguments.Should().Equal(new Dictionary<string, object?> { ["max"] = 21L, ["name"] = null });
        Stored(_limit.ToText([("max", 1.5), ("name", true)])).Arguments.Should().Equal(new Dictionary<string, object?> { ["max"] = 1.5m, ["name"] = true });
        Stored(_limit.ToText([("max", TimeSpan.FromMinutes(2)), ("name", DayOfWeek.Friday)])).Arguments
            .Should().Equal(new Dictionary<string, object?> { ["max"] = "00:02:00", ["name"] = "Friday" });
    }

    [Fact]
    public void Read_ShouldKeepTheSentencesInsideTheSentence()
    {
        var read = Stored(_refused.ToText([("reason", _refused.ToText([("reason", _limit.ToText([("max", 3), ("name", _closed)]))]))]));

        read.Text.Should().Be("Refused: Refused: Take at most 3 of 'closed'.");
        var outer = read.Arguments["reason"].Should().BeOfType<LocalizableText>().Subject;
        outer.Key.Should().Be("shop.refused");
        var inner = outer.Arguments["reason"].Should().BeOfType<LocalizableText>().Subject;
        inner.Key.Should().Be("shop.limit");
        inner.Arguments["name"].Should().BeOfType<LocalizableText>().Which.Key.Should().Be("shop.closed", "a declared word is said in the reader's language too");
        Stored(_refused.ToText([("reason", new LocalizableText("no"))])).Arguments["reason"].Should().Be("no", "a text from outside is a plain argument");
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[1]")]
    [InlineData("\"text\"")]
    [InlineData("""{"reason":{"args":{}}}""")]
    [InlineData("""{"reason":{"key":5}}""")]
    [InlineData("""{"max":1e400}""")]
    [InlineData("""{"max":1,"max":2}""")]
    public void Read_ShouldKeepTheEnglishTextAlone_WhenTheArgumentsDoNotRead(string arguments)
    {
        var read = StoredSentence.Read("Refused: no", "shop.refused", arguments);

        read.Text.Should().Be("Refused: no");
        read.Key.Should().BeNull();
    }

    [Fact]
    public void Read_ShouldKeepTheTextAlone_WhenTheRowIsOlderThanTheKey()
    {
        StoredSentence.Read("Refused: no", null, null).Should().Be(new LocalizableText("Refused: no"));
    }

    private static LocalizableText Stored(LocalizableText sentence)
    {
        (string? key, string? arguments) = StoredSentence.Columns(sentence);

        return StoredSentence.Read(sentence.Text, key, arguments);
    }

    private static ErrorText Declare(string key, string en) => ScfdErrorText.Of(key, en, "…", "…");
}
