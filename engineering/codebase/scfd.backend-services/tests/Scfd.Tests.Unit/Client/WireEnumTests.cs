using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Client;

/// <summary>A typed console wire field reads its own wire values and rejects any other.</summary>
public sealed class WireEnumTests
{
    [Theory]
    [InlineData(typeof(AiOutcome), "schemaInvalid")]
    [InlineData(typeof(AiErrorKind), "rateLimited")]
    [InlineData(typeof(EventTiming), "endUnknown")]
    [InlineData(typeof(PostDuplicateMatch), "similar")]
    [InlineData(typeof(ExtractionStatus), "unavailable")]
    [InlineData(typeof(AiFailureReason), "useCaseMissing")]
    [InlineData(typeof(PostSubjectType), "unsure")]
    [InlineData(typeof(PostTimeframe), "evergreen")]
    [InlineData(typeof(SubjectRole), "announcement")]
    public void Read_ShouldRoundTripTheWireValue(Type type, string wire)
    {
        var value = JsonSerializer.Deserialize($"\"{wire}\"", type, JsonOptionsConstants.Default);

        JsonSerializer.Serialize(value, type, JsonOptionsConstants.Default).Should().Be($"\"{wire}\"");
    }

    [Theory]
    [InlineData(typeof(AiOutcome))]
    [InlineData(typeof(AiErrorKind))]
    [InlineData(typeof(EventTiming))]
    [InlineData(typeof(PostDuplicateMatch))]
    [InlineData(typeof(ExtractionStatus))]
    [InlineData(typeof(AiFailureReason))]
    [InlineData(typeof(PostSubjectType))]
    [InlineData(typeof(PostTimeframe))]
    [InlineData(typeof(SubjectRole))]
    public void Read_ShouldRejectAnUnknownValue(Type type)
    {
        var read = () => JsonSerializer.Deserialize("\"nope\"", type, JsonOptionsConstants.Default);
        var number = () => JsonSerializer.Deserialize("1", type, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
        number.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("""{"lastCheckOutcome":"WeakNegative"}""")]
    [InlineData("""{"lastCheckRunKind":"post_preview_capture"}""")]
    public void Read_ShouldKeepTheCasingOfAPerFieldVocabulary(string json)
    {
        var link = JsonSerializer.Deserialize<PostLinkModel>(Link(json), JsonOptionsConstants.Default)!;

        JsonSerializer.Serialize(link, JsonOptionsConstants.Default).Should().Contain(json.Trim('{', '}'));
    }

    [Theory]
    [InlineData("""{"lastCheckOutcome":"nope"}""")]
    [InlineData("""{"lastCheckOutcome":0}""")]
    [InlineData("""{"lastCheckRunKind":"post-preview-capture"}""")]
    public void Read_ShouldRejectAnUnknownPerFieldValue(string json)
    {
        var read = () => JsonSerializer.Deserialize<PostLinkModel>(Link(json), JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    private static string Link(string field) =>
        """{"id":"00000000-0000-0000-0000-000000000001","postSourceId":"00000000-0000-0000-0000-000000000002","externalKey":"a","url":"https://a.example","state":"live","role":"primary",""" + field[1..];
}
