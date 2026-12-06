using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;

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
    [InlineData(typeof(ApiKeyScope), "events:read")]
    [InlineData(typeof(DiscoveryState), "captured")]
    [InlineData(typeof(StepOperationStatus), "interrupted")]
    [InlineData(typeof(PostSearchHitKind), "unknown")]
    [InlineData(typeof(RunAttemptOutcome), "rateLimited")]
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
    [InlineData(typeof(ApiKeyScope))]
    [InlineData(typeof(DiscoveryState))]
    [InlineData(typeof(StepOperationStatus))]
    [InlineData(typeof(PostSearchHitKind))]
    [InlineData(typeof(RunAttemptOutcome))]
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
    [InlineData("""{"lastCheckRunKind":"post_preview_capture,post_follow_up_capture"}""")]
    [InlineData("""{"lastCheckOutcome":"WeakNegative,WeakNegative"}""")]
    public void Read_ShouldRejectAnUnknownPerFieldValue(string json)
    {
        var read = () => JsonSerializer.Deserialize<PostLinkModel>(Link(json), JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void RunAttemptOutcome_ShouldWriteCamelCaseOnTheWire_ForEveryStoredLabel()
    {
        var names = Enum.GetNames<FetchOutcome>().Append("Interrupted").Append("Cancelled");

        Enum.GetNames<RunAttemptOutcome>().Should().BeEquivalentTo(names);
        foreach (var outcome in Enum.GetValues<RunAttemptOutcome>())
        {
            string stored = SnakeCaseEnum<RunAttemptOutcome>.ToText(outcome);
            string wire = JsonNamingPolicy.CamelCase.ConvertName(outcome.ToString());
            var attempt = new RunAttemptModel(Guid.Empty, "detail", "a", 1, DateTimeOffset.UnixEpoch, null, outcome, null, null, null, 0);

            string json = JsonSerializer.Serialize(attempt, JsonOptionsConstants.Default);

            stored.Should().Be(JsonNamingPolicy.SnakeCaseLower.ConvertName(outcome.ToString()));
            json.Should().Contain($"\"outcome\":\"{wire}\"");
            JsonSerializer.Deserialize<RunAttemptModel>(json, JsonOptionsConstants.Default)!.Outcome.Should().Be(outcome);
        }
    }

    [Theory]
    [InlineData("\"nope\"")]
    [InlineData("0")]
    [InlineData("\"rate_limited\"")]
    public void Read_ShouldRejectAnUnknownAttemptOutcome(string outcome)
    {
        var attempt = new RunAttemptModel(Guid.Empty, "detail", "a", 1, DateTimeOffset.UnixEpoch, null, null, null, null, null, 0);
        string json = JsonSerializer.Serialize(attempt with { Outcome = RunAttemptOutcome.Ok }, JsonOptionsConstants.Default)
            .Replace("\"outcome\":\"ok\"", "\"outcome\":" + outcome);

        var read = () => JsonSerializer.Deserialize<RunAttemptModel>(json, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void ApiKeyScope_ShouldNameExactlyTheTenantScopes()
    {
        Enum.GetValues<ApiKeyScope>().Select(scope => JsonSerializer.SerializeToElement(scope).GetString())
            .Should().Equal(ScfdScopeConstants.TenantScopes);
    }

    [Fact]
    public void PostSearchHitKind_ShouldNameEveryKindAPostCanStore()
    {
        // posts.kind is the post's kind in lowercase, or "unknown" when extraction named none.
        var stored = Enum.GetNames<PostKind>().Append("Unknown").Select(name => name.ToLowerInvariant());

        Enum.GetValues<PostSearchHitKind>().Select(SnakeCaseEnum<PostSearchHitKind>.ToText).Should().BeEquivalentTo(stored);
    }

    [Fact]
    public void Write_ShouldRefuseAPostKindOutsideTheSet()
    {
        // A post write serializes the envelope in the same statement as its kind column, so this stops the column too.
        var envelope = new PostEnvelope
        {
            Kind = (PostKind)int.MaxValue, Extraction = new ExtractionStamp { NormVersion = "a", RulesVersion = "a" },
        };

        var write = () => StoreJson.Write(envelope);

        write.Should().Throw<JsonException>();
    }

    private static string Link(string field) =>
        """{"id":"00000000-0000-0000-0000-000000000001","postSourceId":"00000000-0000-0000-0000-000000000002","externalKey":"a","url":"https://a.example","state":"live","role":"primary",""" + field[1..];
}
