using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Unit.Store;

/// <summary>Checks that only a real U+0000 leaves a JSON document, never the text that spells its escape.</summary>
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
}
