using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Sources;

/// <summary>The typed console query values: the wire names they read and the values they refuse.</summary>
public sealed class ConsoleQueryEnumTests
{
    [Theory]
    [InlineData("posted", ContentSourcePostSortType.Posted)]
    [InlineData("collected", ContentSourcePostSortType.Collected)]
    [InlineData("deleted", ContentSourcePostSortType.Deleted)]
    public void Sort_ShouldKeepItsWireName(string wire, ContentSourcePostSortType sort)
    {
        var json = JsonSerializer.Serialize(new ContentSourcePostQuery { SortType = sort }, JsonOptionsConstants.Default);

        json.Should().Contain($"\"sortType\":\"{wire}\"");
        JsonSerializer.Deserialize<ContentSourceProcessedQuery>($"{{\"sortType\":\"{wire}\"}}", JsonOptionsConstants.Default)!.SortType.Should().Be(sort);
    }

    [Theory]
    [InlineData("""{"sortType":"eventDate"}""")]
    [InlineData("""{"sortType":1}""")]
    public void Sort_ShouldRefuseAnUnknownValue(string json)
    {
        var posts = () => JsonSerializer.Deserialize<ContentSourcePostQuery>(json, JsonOptionsConstants.Default);
        var processed = () => JsonSerializer.Deserialize<ContentSourceProcessedQuery>(json, JsonOptionsConstants.Default);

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
    public void TryRead_ShouldRefuseAnythingButAName(string value)
    {
        SubjectQueryRules.TryRead<SubjectType>(value, out _).Should().BeFalse();
    }

    [Fact]
    public void TryRead_ShouldReadABlankValueAsNone()
    {
        SubjectQueryRules.TryRead<SubjectType>(" ", out var type).Should().BeTrue();
        type.Should().BeNull();
    }
}
