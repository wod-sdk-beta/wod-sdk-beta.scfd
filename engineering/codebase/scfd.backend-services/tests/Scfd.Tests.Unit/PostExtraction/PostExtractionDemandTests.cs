using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The demand gate's matching: a post qualifies when its tags have a wanted subject type and a node at or under
/// the wanted key.</summary>
public sealed class PostExtractionDemandTests
{
    private static readonly IReadOnlyList<PostExtractionWant> Wanted = PostExtractionDemand.Normalize(
    [
        new() { SubjectType = "Event", Domain = " Style-Fashion " },
        new() { SubjectType = "listing", Domain = "real-estate" },
        new() { SubjectType = "event", Domain = "style-fashion" },
        new() { SubjectType = "opportunity", Domain = "careers" },
        new() { SubjectType = "event", Domain = "Style & Fashion" },
    ]);

    [Fact]
    public void Normalize_ShouldLowercaseTrimDeduplicate_AndDropMalformedPairs()
    {
        Wanted.Should().Equal(new PostExtractionWant { SubjectType = "event", Domain = "style-fashion" },
            new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
    }

    [Fact]
    public void Normalize_ShouldKeepOneOfEachPair()
    {
        var wanted = PostExtractionDemand.Normalize(
        [
            new() { SubjectType = "listing", Domain = "real-estate" },
            new() { SubjectType = "Listing", Domain = "real-estate"},
            new() { SubjectType = "event", Domain = "sports"},
            new() { SubjectType = "event", Domain = "sports"},
            new() { SubjectType = "event", Domain = "sports"},
        ]);

        wanted.Should().Equal(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" },
            new PostExtractionWant { SubjectType = "event", Domain = "sports"});
    }

    [Theory]
    [InlineData("event", "style-fashion", "extract-event")]
    [InlineData("event", "style-fashion/womens-fashion", "extract-event")]
    [InlineData("listing", "real-estate/apartments/rent", "extract-listing")]
    [InlineData("event", "style-fashion-tech", null)]
    [InlineData("event", "style", null)]
    [InlineData("event", "real-estate", null)]
    [InlineData("listing", "style-fashion", null)]
    [InlineData("none", "style-fashion", null)]
    [InlineData("unsure", "style-fashion", null)]
    public void Match_ShouldWantTheTypeWithANodeAtOrUnderTheKey(string subjectType, string node, string? expected)
    {
        PostExtractionDemand.Match(Wanted, subjectType, [new PostTagsDomain(node, true)]).Should().Be(expected);
    }

    [Fact]
    public void Match_ShouldAcceptASecondaryNode_AndNothingWhenNothingIsWanted()
    {
        PostTagsDomain[] domains = [new("business-and-finance", true), new("style-fashion/mens-fashion", false)];

        PostExtractionDemand.Match(Wanted, "event", domains).Should().Be("extract-event");
        PostExtractionDemand.Match([], "event", domains).Should().BeNull();
        PostExtractionDemand.Match(Wanted, "event", []).Should().BeNull();
    }

    [Fact]
    public void IsValid_ShouldTakeOnlyEventOrListingWithATaxonomyKey()
    {
        PostExtractionDemand.IsValid(new() { SubjectType = "listing", Domain = "real-estate/apartments" }).Should().BeTrue();
        PostExtractionDemand.IsValid(new() { SubjectType = "listing", Domain = "" }).Should().BeFalse();
        PostExtractionDemand.IsValid(new() { SubjectType = "none", Domain = "real-estate" }).Should().BeFalse();
        PostExtractionDemand.IsValid(new() { SubjectType = "event", Domain = "style-fashion/" }).Should().BeFalse();
    }
}
