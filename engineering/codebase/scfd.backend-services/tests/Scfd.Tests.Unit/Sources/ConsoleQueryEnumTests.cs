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
    [InlineData("posted", PostSourcePostSortType.Posted)]
    [InlineData("collected", PostSourcePostSortType.Collected)]
    [InlineData("deleted", PostSourcePostSortType.Deleted)]
    public void Sort_ShouldKeepItsWireName(string wire, PostSourcePostSortType sort)
    {
        var json = JsonSerializer.Serialize(new PostSourcePostQuery { SortType = sort }, JsonOptionsConstants.Default);

        json.Should().Contain($"\"sortType\":\"{wire}\"");
        JsonSerializer.Deserialize<PostSourceProcessedQuery>($"{{\"sortType\":\"{wire}\"}}", JsonOptionsConstants.Default)!.SortType.Should().Be(sort);
    }

    [Theory]
    [InlineData("""{"sortType":"eventDate"}""")]
    [InlineData("""{"sortType":1}""")]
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
        SubjectQueryRules.TryRead<SubjectRoleType>(value, out var role).Should().BeTrue();
        role.Should().Be(SubjectRoleType.Mention);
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
