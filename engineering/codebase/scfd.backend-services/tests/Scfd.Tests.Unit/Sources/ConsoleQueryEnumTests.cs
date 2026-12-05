using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The typed console query values: the wire names they read and the values they refuse.</summary>
public sealed class ConsoleQueryEnumTests
{
    [Theory]
    [InlineData("posted", PostSourcePostSort.Posted)]
    [InlineData("collected", PostSourcePostSort.Collected)]
    [InlineData("deleted", PostSourcePostSort.Deleted)]
    public void Sort_ShouldKeepItsWireName(string wire, PostSourcePostSort sort)
    {
        var json = JsonSerializer.Serialize(new PostSourcePostQuery { Sort = sort }, JsonOptionsConstants.Default);

        json.Should().Contain($"\"sort\":\"{wire}\"");
        JsonSerializer.Deserialize<PostSourceProcessedQuery>($"{{\"sort\":\"{wire}\"}}", JsonOptionsConstants.Default)!.Sort.Should().Be(sort);
    }

    [Theory]
    [InlineData("""{"sort":"eventDate"}""")]
    [InlineData("""{"sort":1}""")]
    public void Sort_ShouldRefuseAnUnknownValue(string json)
    {
        var posts = () => JsonSerializer.Deserialize<PostSourcePostQuery>(json, JsonOptionsConstants.Default);
        var processed = () => JsonSerializer.Deserialize<PostSourceProcessedQuery>(json, JsonOptionsConstants.Default);

        posts.Should().Throw<JsonException>();
        processed.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("mention")]
    [InlineData(" Mention ")]
    public void TryRead_ShouldIgnoreCaseAndOuterSpaces(string value)
    {
        SubjectQueryRules.TryRead<SubjectRole>(value, out var role).Should().BeTrue();
        role.Should().Be(SubjectRole.Mention);
    }

    [Theory]
    [InlineData("news")]
    [InlineData("0")]
    [InlineData("event,listing")]
    public void TryRead_ShouldRefuseAnythingButAName(string value) =>
        SubjectQueryRules.TryRead<SubjectType>(value, out _).Should().BeFalse();

    [Fact]
    public void TryRead_ShouldReadABlankValueAsNone()
    {
        SubjectQueryRules.TryRead<SubjectType>(" ", out var type).Should().BeTrue();
        type.Should().BeNull();
    }
}
