using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace Scfd.Tests.Unit.Client;

/// <summary>A typed console wire field reads its own wire values and rejects any other.</summary>
public sealed class WireEnumTests
{
    [Theory]
    [InlineData(typeof(AiOutcome), "schemaInvalid")]
    [InlineData(typeof(AiErrorKind), "rateLimited")]
    [InlineData(typeof(EventTimingType), "endUnknown")]
    [InlineData(typeof(PostDuplicateMatchType), "similar")]
    [InlineData(typeof(ExtractionStatus), "unavailable")]
    [InlineData(typeof(AiFailureReasonType), "useCaseMissing")]
    [InlineData(typeof(PostSubjectType), "unsure")]
    [InlineData(typeof(PostTimeframeType), "evergreen")]
    [InlineData(typeof(SubjectRoleType), "announcement")]
    [InlineData(typeof(ApiKeyScopeType), "events:read")]
    [InlineData(typeof(DiscoveryStatus), "captured")]
    [InlineData(typeof(StepOperationStatus), "interrupted")]
    [InlineData(typeof(PostSearchHitType), "unknown")]
    [InlineData(typeof(RunAttemptOutcomeType), "rateLimited")]
    [InlineData(typeof(RunSectionStatus), "notReached")]
    public void Read_ShouldRoundTripTheWireValue(Type type, string wire)
    {
        var value = JsonSerializer.Deserialize($"\"{wire}\"", type, JsonOptionsConstants.Default);

        JsonSerializer.Serialize(value, type, JsonOptionsConstants.Default).Should().Be($"\"{wire}\"");
    }

    [Theory]
    [InlineData(typeof(AiOutcome))]
    [InlineData(typeof(AiErrorKind))]
    [InlineData(typeof(EventTimingType))]
    [InlineData(typeof(PostDuplicateMatchType))]
    [InlineData(typeof(ExtractionStatus))]
    [InlineData(typeof(AiFailureReasonType))]
    [InlineData(typeof(PostSubjectType))]
    [InlineData(typeof(PostTimeframeType))]
    [InlineData(typeof(SubjectRoleType))]
    [InlineData(typeof(ApiKeyScopeType))]
    [InlineData(typeof(DiscoveryStatus))]
    [InlineData(typeof(StepOperationStatus))]
    [InlineData(typeof(PostSearchHitType))]
    [InlineData(typeof(RunAttemptOutcomeType))]
    [InlineData(typeof(RunSectionStatus))]
    public void Read_ShouldRejectAnUnknownValue(Type type)
    {
        var read = () => JsonSerializer.Deserialize("\"nope\"", type, JsonOptionsConstants.Default);
        var number = () => JsonSerializer.Deserialize("1", type, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
        number.Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("""{"lastCheckOutcomeType":"WeakNegative"}""")]
    [InlineData("""{"lastCheckRunType":"post_preview_capture"}""")]
    public void Read_ShouldKeepTheCasingOfAPerFieldVocabulary(string json)
    {
        var link = JsonSerializer.Deserialize<PostLinkModel>(Link(json), JsonOptionsConstants.Default)!;

        JsonSerializer.Serialize(link, JsonOptionsConstants.Default).Should().Contain(json.Trim('{', '}'));
    }

    [Theory]
    [InlineData("""{"lastCheckOutcomeType":"nope"}""")]
    [InlineData("""{"lastCheckOutcomeType":0}""")]
    [InlineData("""{"lastCheckRunType":"post-preview-capture"}""")]
    [InlineData("""{"lastCheckRunType":"post_preview_capture,post_follow_up_capture"}""")]
    [InlineData("""{"lastCheckOutcomeType":"WeakNegative,WeakNegative"}""")]
    public void Read_ShouldRejectAnUnknownPerFieldValue(string json)
    {
        var read = () => JsonSerializer.Deserialize<PostLinkModel>(Link(json), JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void RunAttemptOutcome_ShouldWriteCamelCaseOnTheWire_ForEveryStoredLabel()
    {
        var names = Enum.GetNames<FetchOutcomeType>().Append("Interrupted").Append("Cancelled");

        Enum.GetNames<RunAttemptOutcomeType>().Should().BeEquivalentTo(names);
        foreach (var outcome in Enum.GetValues<RunAttemptOutcomeType>())
        {
            string stored = SnakeCaseEnum<RunAttemptOutcomeType>.ToText(outcome);
            string wire = JsonNamingPolicy.CamelCase.ConvertName(outcome.ToString());
            var attempt = new RunAttemptModel(Guid.Empty, "detail", "a", 1, DateTimeOffset.UnixEpoch, null, outcome, null, null, null, 0);

            string json = JsonSerializer.Serialize(attempt, JsonOptionsConstants.Default);

            stored.Should().Be(JsonNamingPolicy.SnakeCaseLower.ConvertName(outcome.ToString()));
            json.Should().Contain($"\"outcomeType\":\"{wire}\"");
            JsonSerializer.Deserialize<RunAttemptModel>(json, JsonOptionsConstants.Default)!.OutcomeType.Should().Be(outcome);
        }
    }

    [Theory]
    [InlineData("\"nope\"")]
    [InlineData("0")]
    [InlineData("\"rate_limited\"")]
    public void Read_ShouldRejectAnUnknownAttemptOutcome(string outcome)
    {
        var attempt = new RunAttemptModel(Guid.Empty, "detail", "a", 1, DateTimeOffset.UnixEpoch, null, null, null, null, null, 0);
        string json = JsonSerializer.Serialize(attempt with { OutcomeType = RunAttemptOutcomeType.Ok }, JsonOptionsConstants.Default)
            .Replace("\"outcomeType\":\"ok\"", "\"outcomeType\":" + outcome);

        var read = () => JsonSerializer.Deserialize<RunAttemptModel>(json, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void ApiKeyScope_ShouldNameExactlyTheTenantScopes()
    {
        Enum.GetValues<ApiKeyScopeType>().Select(scope => JsonSerializer.SerializeToElement(scope).GetString())
            .Should().Equal(ScfdScopeConstants.TenantScopes);
    }

    [Fact]
    public void PostSearchHitKind_ShouldNameEveryKindAPostCanStore()
    {
        // posts.kind is the post's kind in lowercase, or "unknown" when extraction named none.
        var stored = Enum.GetNames<PostType>().Append("Unknown").Select(name => name.ToLowerInvariant());

        Enum.GetValues<PostSearchHitType>().Select(SnakeCaseEnum<PostSearchHitType>.ToText).Should().BeEquivalentTo(stored);
    }

    [Fact]
    public void Write_ShouldRefuseAPostKindOutsideTheSet()
    {
        // A post write serializes the envelope in the same statement as its kind column, so this stops the column too.
        var envelope = new PostEnvelope
        {
            Type = (PostType)int.MaxValue, Extraction = new ExtractionStamp { NormVersion = "a", RulesVersion = "a" },
        };

        var write = () => StoreJson.Write(envelope);

        write.Should().Throw<JsonException>();
    }

    private static string Link(string field)
    {
        return """{"id":"00000000-0000-0000-0000-000000000001","contentSourceId":"00000000-0000-0000-0000-000000000002","externalKey":"a","url":"https://a.example","status":"live","roleType":"primary",""" + field[1..];
    }
}
