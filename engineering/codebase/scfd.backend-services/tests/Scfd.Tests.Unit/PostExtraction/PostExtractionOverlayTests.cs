using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The event kind and the estimated dates an <c>extract-event</c> answer writes onto a post, and how the wire and
/// the prompts read them.</summary>
public sealed class PostExtractionOverlayTests
{
    private const string Occurrence = """{"starts":"2026-12","ends":"2027-01","precisionLevel":"month","certaintyType":"estimated","evidence":"in December"}""";

    [Fact]
    public void Apply_ShouldEstimateTheStartAndEnd_OfAnUndatedPost()
    {
        var estimated = PostExtractionOverlay.Apply(Envelope(), Stored());

        estimated.Dates.Should().HaveCount(2);
        estimated.Dates[0].Should().Be(new PostDate
        {
            RoleType = DateRoleType.Start, Value = "2026-12", PrecisionLevel = DatePrecisionLevel.Month, Raw = "in December", CertaintyType = DateCertaintyType.Estimated,
        });
        estimated.Dates[1].RoleType.Should().Be(DateRoleType.End);
        estimated.Dates[1].Value.Should().Be("2027-01");
        estimated.Dates[1].CertaintyType.Should().Be(DateCertaintyType.Estimated);

        var wire = EventSchemaMapper.Map(estimated)!.Value;
        wire.GetProperty("starts").GetProperty("certaintyType").GetString().Should().Be("estimated");
        wire.GetProperty("starts").GetProperty("precisionLevel").GetString().Should().Be("month");
        wire.GetProperty("ends").GetProperty("certaintyType").GetString().Should().Be("estimated");
    }

    [Fact]
    public void Apply_ShouldKeepAStatedStart_AndAStatedEnd()
    {
        var stated = new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day };
        var post = Envelope() with { Dates = [stated] };

        PostExtractionOverlay.Apply(post, Stored()).Should().Be(post with { FormatType = "runway" }, "a stated start always wins");
        EventSchemaMapper.Map(post)!.Value.GetProperty("starts").GetProperty("certaintyType").GetString().Should().Be("stated");

        var end = new PostDate { RoleType = DateRoleType.End, Value = "2027-01-05", PrecisionLevel = DatePrecisionLevel.Day };
        var mixed = PostExtractionOverlay.Apply(Envelope() with { Dates = [end] }, Stored());
        mixed.Dates.Should().HaveCount(2);
        mixed.Dates.Single(date => date.RoleType == DateRoleType.End).Should().BeSameAs(end);
        mixed.Dates.Single(date => date.RoleType == DateRoleType.Start).CertaintyType.Should().Be(DateCertaintyType.Estimated);
    }

    [Fact]
    public void Apply_ShouldWriteOnlyTheEventKind_WithoutAnOccurrence()
    {
        var post = Envelope();

        PostExtractionOverlay.Apply(post, null).Should().BeSameAs(post);
        PostExtractionOverlay.Apply(post, StoredEventExtraction.Read(true, "runway", null)).Should().Be(post with { FormatType = "runway" });
        PostExtractionOverlay.Apply(post, StoredEventExtraction.Read(true, null, null)).Should().BeSameAs(post);
        StoredEventExtraction.Read(false, "runway", Occurrence).Should().BeNull();
        StoredEventExtraction.Read(true, "runway", "{\"broken\":1}")!.First.Should().BeNull();
    }

    [Theory]
    [InlineData("runway", "runway")]
    [InlineData("trade-fair", "trade-fair")]
    [InlineData("unsure", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Apply_ShouldTakeTheFormatAsTheEventKind_AndTheWireItsKind(string? format, string? kind)
    {
        var applied = PostExtractionOverlay.Apply(Envelope(), StoredEventExtraction.Read(true, format, Occurrence));

        applied.FormatType.Should().Be(kind, "an unsure or missing format names no kind");
        var wire = EventSchemaMapper.Map(applied)!.Value;
        wire.GetProperty("kind").ValueKind.Should().Be(kind is null ? JsonValueKind.Null : JsonValueKind.String);
        if (kind is not null)
            wire.GetProperty("kind").GetString().Should().Be(kind);
        wire.TryGetProperty("classification", out _).Should().BeFalse("relevance is each subscriber's call");
    }

    [Fact]
    public void EventKind_ShouldBeOmittedFromTheStoredEnvelope_WhenNone()
    {
        JsonSerializer.Serialize(Envelope(), WoW.Two.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default)
            .Should().NotContain("formatType", "posts without an event answer keep their bytes");
        JsonSerializer.Serialize(Envelope() with { FormatType = "runway" }, WoW.Two.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default)
            .Should().Contain("\"formatType\":\"runway\"");
    }

    [Fact]
    public void StatedDate_ShouldWriteNoCertainty_SoStoredPostsKeepTheirBytes()
    {
        var stated = new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day };

        JsonSerializer.Serialize(stated, WoW.Two.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default)
            .Should().NotContain("certainty");
    }

    [Fact]
    public void PromptDates_ShouldLeaveOutEstimates()
    {
        var estimated = PostExtractionOverlay.Apply(Envelope(), Stored());

        PostTagsContent.Dates(estimated.Dates).Should().Be("none", "no prompt reads a model's own estimate as the post's");
        var stated = new PostDate { RoleType = DateRoleType.Deadline, Value = "2026-11-30", PrecisionLevel = DatePrecisionLevel.Day };
        PostTagsContent.Dates([.. estimated.Dates, stated]).Should().Be("deadline: 2026-11-30");
    }

    private static PostEnvelope Envelope() => new()
    {
        Type = PostType.Event, Title = "Tashkent Fashion Week", Text = "The show returns in December.",
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    private static StoredEventExtraction Stored() => StoredEventExtraction.Read(true, "runway", Occurrence)!;
}
