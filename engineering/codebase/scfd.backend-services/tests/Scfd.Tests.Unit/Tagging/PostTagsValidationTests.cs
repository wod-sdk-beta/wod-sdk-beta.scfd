using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;

namespace Scfd.Tests.Unit.Tagging;

/// <summary>An answer checked against the active taxonomy: unknown nodes become flags, never stored nodes.</summary>
public sealed class PostTagsValidationTests
{
    private static readonly HashSet<string> Active = ["style-fashion", "style-fashion/womens-fashion", "business-and-finance"];

    [Fact]
    public void Validate_ShouldFlagAnUnknownNodeWithItsValue_AndStoreOnlyKnownNodes()
    {
        var tags = PostTagsValidation.Validate(Answer() with
        {
            Domains = [new("fashion-tech", true), new("style-fashion/womens-fashion", false), new("STYLE-FASHION", false)],
        }, Active);

        tags.Domains.Select(domain => domain.Node).Should().Equal("style-fashion/womens-fashion", "style-fashion");
        tags.Domains.Count(domain => domain.Primary).Should().Be(1);
        tags.Domains[0].Primary.Should().BeTrue("the first known node is primary when the model's primary was unknown");
        tags.Flags.Should().ContainSingle().Which.Should().Be(new PostTagsFlag("domains", PostTagsValidation.UnknownNode, "fashion-tech"));
    }

    [Fact]
    public void Validate_ShouldKeepTheModelsPrimary_FirstAndAlone()
    {
        var tags = PostTagsValidation.Validate(Answer() with
        {
            Domains = [new("business-and-finance", false), new("style-fashion", true), new("style-fashion/womens-fashion", true)],
        }, Active);

        tags.Domains.Should().Equal(new PostTagsDomain("style-fashion", true), new PostTagsDomain("business-and-finance", false),
            new PostTagsDomain("style-fashion/womens-fashion", false));
    }

    [Fact]
    public void Validate_ShouldNormalizeTopicsToEnglishSlugs_AndFlagTheRest()
    {
        var tags = PostTagsValidation.Validate(Answer() with { Topics = ["Textile Fair", "textile-fair", "текстиль", "Women's wear", "  "] }, Active);

        tags.Topics.Should().Equal("textile-fair", "womens-wear");
        tags.Flags.Should().ContainSingle().Which.Should().Be(new PostTagsFlag("topics", PostTagsValidation.NotEnglish, "текстиль"));
    }

    [Fact]
    public void Validate_ShouldScrubContacts_FromEveryTextTheModelWrote()
    {
        var tags = PostTagsValidation.Validate(Answer() with
        {
            TitleEn = "Flat, call +998 90 123 45 67",
            About = "Write @seller_test or seller@example.uz, https://t.me/seller_test",
            Topics = ["rent", "@seller_test", "call 90 123 45 67"],
            Domains = [new("@seller_test", true)],
            Flags = [new("subjectType", "the post says wa.me/998901234567", "tel 90 123 45 67")],
        }, Active);

        tags.TitleEn.Should().Be("Flat, call [phone]");
        tags.About.Should().Be("Write … or …, https://…");
        tags.Topics.Should().Equal("rent");
        tags.Flags.Should().Equal(new PostTagsFlag("subjectType", "the post says …", "tel [phone]"),
            new PostTagsFlag("domains", PostTagsValidation.UnknownNode, "…"));
    }

    [Theory]
    [InlineData("Flat 650 000 000 sum, deposit 11 400 $")]
    [InlineData("Fair 2026-12-20 18:00")]
    [InlineData("Fair 20.12-27.12.2026")]
    [InlineData("Floor 3/9, 62.5 m2")]
    public void Validate_ShouldKeepPricesDatesFloorsAndAreas_BesideAContact(string line)
    {
        var tags = PostTagsValidation.Validate(Answer() with { About = $"{line}; @seller_test" }, Active);

        tags.About.Should().Be($"{line}; …");
    }

    [Fact]
    public void Validate_ShouldScrubBeforeItCuts_SoNoPartOfANumberStays()
    {
        string filler = new('x', 192);

        var tags = PostTagsValidation.Validate(Answer() with { About = $"{filler} +998901234567" }, Active);

        tags.About.Should().Be($"{filler} [phone]");
    }

    [Fact]
    public void Validate_ShouldFlagAnUnsurePick_WhenTheModelGaveNoReason()
    {
        var tags = PostTagsValidation.Validate(Answer() with
        {
            SubjectType = PostSubjectType.Unsure, TimeframeType = PostTimeframeType.Unsure,
            Flags = [new("subjectType", "a job call", "opportunity")],
        }, Active);

        tags.SubjectType.Should().Be("unsure");
        tags.Timeframe.Should().Be("unsure");
        tags.Flags.Should().Equal(new PostTagsFlag("subjectType", "a job call", "opportunity"),
            new PostTagsFlag("timeframeType", "the model chose unsure", null));
    }

    [Fact]
    public void Validate_ShouldClampNumbersAndDropAnUnreadableLanguage()
    {
        var tags = PostTagsValidation.Validate(Answer() with { Confidence = 1.7, Items = -3, Language = "Russian" }, Active);

        tags.Confidence.Should().Be(1m);
        tags.Items.Should().Be(0);
        tags.Language.Should().BeNull();
    }

    [Fact]
    public void Schema_ShouldRequireEveryFieldAndNameTheClosedValues()
    {
        var schema = JsonNode.Parse(PostTagsDefinition.OutputSchema)!.AsObject();

        schema["required"]!.AsArray().Select(node => node!.GetValue<string>()).Should().BeEquivalentTo(
            "subjectType", "domains", "topics", "about", "timeframeType", "items", "language", "confidence", "titleEn", "flags");
        schema["additionalProperties"]!.GetValue<bool>().Should().BeFalse();
        schema["properties"]!["subjectType"]!["enum"]!.AsArray().Select(node => node!.GetValue<string>())
            .Should().Equal("event", "listing", "none", "unsure");
        schema["properties"]!["timeframeType"]!["enum"]!.AsArray().Select(node => node!.GetValue<string>())
            .Should().Equal("upcoming", "ongoing", "past", "evergreen", "unsure");
    }

    [Fact]
    public void Parse_ShouldReadAnAnswer_RepairItsEnumsAndProperties_AndRefuseAWrongShape()
    {
        string json = JsonSerializer.Serialize(new
        {
            subjectType = "listing", domains = new[] { new { node = "real-estate", primary = true } }, topics = new[] { "rent" },
            about = "a flat", timeframeType = "evergreen", items = 1, language = "ru", confidence = 0.8, titleEn = "Flat for rent",
            flags = Array.Empty<object>(),
        });

        PostTagsDefinition.Parse(json)!.SubjectType.Should().Be(PostSubjectType.Listing);
        var repaired = PostTagsDefinition.Parse(json.Replace("\"listing\"", "\"job\"").Replace("\"flags\"", "\"extra\":1,\"flags\""))!;
        repaired.SubjectType.Should().Be(PostSubjectType.Unsure);
        repaired.Flags.Should().Equal(new PostTagsFlag("subjectType", "value outside the list", "job"),
            new PostTagsFlag("extra", "unknown field", null));
        PostTagsDefinition.Parse(json.Replace("\"items\":1", "\"items\":\"one\"")).Should().BeNull();
        PostTagsDefinition.Parse(json.Replace("\"topics\":[\"rent\"]", "\"topics\":\"rent\"")).Should().BeNull();
        PostTagsDefinition.Parse("not json").Should().BeNull();
    }

    internal static PostTagsAnswer Answer()
    {
        return new(PostSubjectType.Event, [new("style-fashion", true)], ["fashion-week"], "a fashion week",
            PostTimeframeType.Upcoming, 1, "uz", 0.9, "Tashkent Fashion Week", []);
    }
}
