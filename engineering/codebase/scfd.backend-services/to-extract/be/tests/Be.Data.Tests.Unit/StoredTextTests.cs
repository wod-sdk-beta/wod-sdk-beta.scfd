using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Postgres.Text;

namespace Be.Data.Tests.Unit;

/// <summary>Checks that only a real U+0000 leaves a text or a document, never the text that spells its escape.</summary>
public sealed class StoredTextTests
{
    [Theory]
    [InlineData("""{"a":"x\u0000y"}""", """{"a":"xy"}""")]
    [InlineData("""{"a":"\u0000\u0000"}""", """{"a":""}""")]
    [InlineData("""{"a":"x\\u0000y"}""", """{"a":"x\\u0000y"}""")]
    [InlineData("""{"a":"x\\\u0000y"}""", """{"a":"x\\y"}""")]
    [InlineData("""{"a":"\n\u0000\u0001"}""", """{"a":"\n\u0001"}""")]
    public void CleanJson_ShouldRemoveOnlyTheEscapedCharacter(string json, string expected)
    {
        StoredText.CleanJson(json).Should().Be(expected);
    }

    [Fact]
    public void Clean_ShouldRemoveTheCharacter_AndKeepNull()
    {
        StoredText.Clean("x\0y\0").Should().Be("xy");
        StoredText.Clean(null).Should().BeNull();
    }

    [Fact]
    public void CleanJson_ShouldReadAnElement_AndKeepNull()
    {
        var element = JsonSerializer.Deserialize<JsonElement>("""{"a":"x\u0000y"}""");

        StoredText.CleanJson((JsonElement?)element).Should().Be("""{"a":"xy"}""");
        StoredText.CleanJson((JsonElement?)null).Should().BeNull();
    }
}
