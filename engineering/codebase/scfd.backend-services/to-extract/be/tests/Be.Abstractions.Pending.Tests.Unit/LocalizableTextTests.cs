using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the kept sentence: where its key comes from, and a JSON that is its text alone.</summary>
public sealed class LocalizableTextTests
{
    // Instance fields: the assembly's static texts are what DeclaredErrorTexts is tested on.
    private readonly ErrorText _closed = Declare("shop.closed", "The shop is closed.");
    private readonly ErrorText _limit = Declare("shop.limit", "Take at most {max} of '{name}'.");

    [Fact]
    public void ToText_ShouldKeepTheKeyAndTheArguments_WhenTheTextTakesSome()
    {
        var sentence = _limit.ToText([("name", "tea"), ("max", 3)]);

        sentence.Text.Should().Be("Take at most 3 of 'tea'.");
        sentence.Key.Should().Be("shop.limit");
        sentence.Arguments.Should().BeEquivalentTo(new Dictionary<string, object?> { ["max"] = 3, ["name"] = "tea" });
    }

    [Fact]
    public void ToText_ShouldReturnOneInstance_WhenTheTextTakesNoArgument()
    {
        _closed.ToText().Should().BeSameAs(_closed.ToText());
        _closed.ToText().Arguments.Should().BeEmpty();
    }

    [Fact]
    public void ToText_ShouldThrow_WhenTheArgumentsAreNotThoseOfTheText()
    {
        FluentActions.Invoking(() => _limit.ToText()).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => _limit.ToText([("max", 3), ("title", "tea")])).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => _closed.ToText([("max", 3)])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Of_ShouldKeepWhatTheErrorWasBuiltFrom_WhenItsTextIsDeclared()
    {
        var sentence = LocalizableText.Of(_limit.ToError(AppErrorType.Conflict, [("max", 3), ("name", "tea")]));

        sentence.Should().Be(_limit.ToText([("max", 3), ("name", "tea")]));
        sentence.Arguments.Should().BeEquivalentTo(new Dictionary<string, object?> { ["max"] = 3, ["name"] = "tea" }, "a reserved entry is no argument");
    }

    [Fact]
    public void Of_ShouldKeepTheMessageAlone_WhenTheErrorWroteItsOwn()
    {
        var sentence = LocalizableText.Of(AppErrorFactory.Conflict("The kettle is cold."));

        sentence.Text.Should().Be("The kettle is cold.");
        sentence.Key.Should().BeNull();
    }

    [Fact]
    public void Conversion_ShouldGiveNoKey_WhenTheTextComesFromOutside()
    {
        LocalizableText? sentence = "Provider said no.";
        LocalizableText? none = (string?)null;

        sentence!.Key.Should().BeNull();
        sentence.ToString().Should().Be("Provider said no.");
        none.Should().BeNull();
    }

    [Fact]
    public void Equals_ShouldTellASentenceFromTheSameTextWithoutItsKey()
    {
        _closed.ToText().Should().NotBe(new LocalizableText(_closed.Text));
        _closed.ToText().GetHashCode().Should().Be(new LocalizableText(_closed.Text, _closed.Key, null).GetHashCode());
    }

    [Fact]
    public void Json_ShouldBeTheTextAlone_WhicheverWayItIsWritten()
    {
        var note = new Note(_limit.ToText([("max", 3), ("name", "tea")]), null);

        string json = JsonSerializer.Serialize(note);
        var said = new JsonSerializerOptions { Converters = { new LocalizableTextJsonConverter(sentence => sentence.Key!) } };

        json.Should().Be(JsonSerializer.Serialize(new { Message = "Take at most 3 of 'tea'.", Other = (string?)null }));
        JsonSerializer.Serialize(note, said).Should().Be("""{"Message":"shop.limit","Other":null}""", "a converter of the options goes before the type's own");
        JsonSerializer.Deserialize<Note>(json)!.Message.Should().Be(new LocalizableText("Take at most 3 of 'tea'."));
    }

    private static ErrorText Declare(string key, string text) => new(key, text, new Dictionary<string, string>());

    private sealed record Note(LocalizableText? Message, LocalizableText? Other);
}
