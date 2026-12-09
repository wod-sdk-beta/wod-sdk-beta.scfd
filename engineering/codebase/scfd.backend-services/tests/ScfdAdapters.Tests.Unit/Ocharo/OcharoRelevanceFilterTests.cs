using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary><c>ocharo-relevance-v1</c>: what the rules pass, plus a post the model tagged an event under
/// <c>style-fashion</c> at 0.5 or above.</summary>
/// <remarks>The filter once read a relevance verdict the tags gave for the wanted pairs; it now reads the tags. The table
/// below lists, for tags as the overlay writes them, what that verdict was for Ocharo's pair and whether the old filter
/// passed the post, and checks the filter still decides the same.</remarks>
public sealed class OcharoRelevanceFilterTests
{
    private const string RulesYesTitle = "Fashline 2026";
    private const string RulesNoTitle = "Evening at the gallery";

    [Fact]
    public void Filter_passes_what_the_rules_pass_whatever_the_tags()
    {
        var filter = new OcharoRelevanceFilter();

        filter.Key.Should().Be("ocharo-relevance-v1");
        filter.IsMatch(Envelope(RulesYesTitle)).Should().BeTrue();
        filter.IsMatch(Overlaid(Envelope(RulesYesTitle), "listing", "real-estate", 0.95)).Should().BeTrue();
    }

    /// <summary>Each row: the tags' subject type, node, the answer's confidence and tier; the verdict the removed
    /// classification step gave for Ocharo's pair; and whether the old filter passed the post the rules reject.</summary>
    [Theory]
    [InlineData("event", "style-fashion", 0.9, false, "relevant", true)]
    [InlineData("event", "style-fashion/womens-fashion", 0.9, false, "relevant", true)]
    [InlineData("event", "style-fashion", 0.5, false, "relevant", true)]
    [InlineData("event", "style-fashion", 0.49, false, "relevant", false)]
    [InlineData("event", "style-fashion", null, false, "relevant", false)]
    [InlineData("event", "style-fashion", null, true, "relevant", false)]
    [InlineData("event", "business-and-finance", 0.9, false, "irrelevant", false)]
    [InlineData("event", null, 0.9, false, "uncertain", false)]
    [InlineData("listing", "style-fashion", 0.9, false, "irrelevant", false)]
    [InlineData("listing", "real-estate", 0.9, false, "irrelevant", false)]
    [InlineData("none", "style-fashion", 0.9, false, "irrelevant", false)]
    [InlineData("unsure", "style-fashion", 0.9, false, "uncertain", false)]
    public void Filter_decides_as_the_old_verdict_did(string subjectType, string? node, double? confidence, bool rule, string oldVerdict,
        bool oldPassed)
    {
        var post = Overlaid(Envelope(RulesNoTitle), subjectType, node, confidence, rule);

        new OcharoFashionFilter().IsMatch(post).Should().BeFalse();
        new OcharoRelevanceFilter().IsMatch(post).Should().Be(oldPassed, $"the old verdict was {oldVerdict} at {confidence}");
    }

    [Fact]
    public void Filter_counts_only_the_model_tier()
    {
        var filter = new OcharoRelevanceFilter();

        filter.IsMatch(Envelope(RulesNoTitle) with
        {
            Tags =
            [
                new PostTag { Tag = "type:event", Score = 0.9, TierLevel = ExtractionTierLevel.Rules },
                new PostTag { Tag = "domain:style-fashion", Score = 0.9, TierLevel = ExtractionTierLevel.Rules },
            ],
        }).Should().BeFalse("only the model tier's tags count");
        filter.IsMatch(Envelope(RulesNoTitle) with
        {
            Tags =
            [
                new PostTag { Tag = "type:event", Score = 0.9, TierLevel = ExtractionTierLevel.SmallModel },
                new PostTag { Tag = "domain:style-fashion", Score = 0.3, TierLevel = ExtractionTierLevel.SmallModel },
            ],
        }).Should().BeFalse("both tags must reach the minimum");
    }

    [Theory]
    [InlineData(RulesYesTitle)]
    [InlineData(RulesNoTitle)]
    [InlineData("Craft fair at the bazaar")]
    public void Filter_selects_exactly_the_rules_without_model_tags(string title)
    {
        var post = Envelope(title);

        new OcharoRelevanceFilter().IsMatch(post).Should().Be(new OcharoFashionFilter().IsMatch(post));
    }

    private static PostEnvelope Envelope(string title) => new()
    {
        Type = PostType.Event, Title = title, Text = title + " in Tashkent.",
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    /// <summary>Adds the tags the post-tags overlay writes for an answer: <c>type:{subjectType}</c> unless it is unsure, then
    /// the node and each ancestor, every tag scored with the answer's confidence; a rule's tags take tier
    /// <see cref="ExtractionTierLevel.Rules"/> and no score.</summary>
    private static PostEnvelope Overlaid(PostEnvelope envelope, string subjectType, string? node, double? confidence, bool rule = false)
    {
        var keys = new List<string>();
        if (subjectType != "unsure")
            keys.Add("type:" + subjectType);
        for (var current = node; !string.IsNullOrEmpty(current); current = current.LastIndexOf('/') is var cut and > 0 ? current[..cut] : null)
            keys.Add("domain:" + current);

        var tier = rule ? ExtractionTierLevel.Rules : ExtractionTierLevel.SmallModel;
        return envelope with
        {
            Tags = [.. keys.Select(key => new PostTag { Tag = key, Score = rule ? null : confidence, TierLevel = tier, Version = rule ? "section-implied@1" : "post-tags@1" })],
        };
    }
}
