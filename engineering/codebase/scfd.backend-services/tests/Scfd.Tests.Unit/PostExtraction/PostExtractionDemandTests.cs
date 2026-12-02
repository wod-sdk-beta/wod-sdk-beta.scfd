using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace Scfd.Tests.Unit.PostExtraction;

/// <summary>The demand gate's matching: a post qualifies when its tags have a wanted subject type and a node at or under
/// the wanted key, and the pair names no container or the post's own.</summary>
public sealed class PostExtractionDemandTests
{
    private static readonly Guid Pool = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid TenantA = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid TenantB = Guid.Parse("00000000-0000-0000-0000-00000000000c");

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
    public void Normalize_ShouldKeepAPairPerContainer_UnlessTheSamePairIsWantedEverywhere()
    {
        var wanted = PostExtractionDemand.Normalize(
        [
            new() { SubjectType = "listing", Domain = "real-estate" },
            new() { SubjectType = "Listing", Domain = "real-estate", ContainerId = TenantA },
            new() { SubjectType = "event", Domain = "sports", ContainerId = TenantA },
            new() { SubjectType = "event", Domain = "sports", ContainerId = TenantA },
            new() { SubjectType = "event", Domain = "sports", ContainerId = TenantB },
        ]);

        wanted.Should().Equal(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" },
            new PostExtractionWant { SubjectType = "event", Domain = "sports", ContainerId = TenantA },
            new PostExtractionWant { SubjectType = "event", Domain = "sports", ContainerId = TenantB });
    }

    [Fact]
    public void Everywhere_ShouldDropAContainerAConfiguredPairNames()
    {
        PostExtractionDemand.Everywhere([new PostExtractionWant { SubjectType = "listing", Domain = "real-estate", ContainerId = TenantA }])
            .Should().Equal(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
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
        PostExtractionDemand.Match(Wanted, Pool, subjectType, [new PostTagsDomain(node, true)]).Should().Be(expected);
    }

    [Fact]
    public void Match_ShouldAcceptASecondaryNode_AndNothingWhenNothingIsWanted()
    {
        PostTagsDomain[] domains = [new("business-and-finance", true), new("style-fashion/mens-fashion", false)];

        PostExtractionDemand.Match(Wanted, Pool, "event", domains).Should().Be("extract-event");
        PostExtractionDemand.Match([], Pool, "event", domains).Should().BeNull();
        PostExtractionDemand.Match(Wanted, Pool, "event", []).Should().BeNull();
    }

    [Fact]
    public void Match_ShouldApplyAContainersPairOnlyToItsOwnPosts_AndAnUnscopedPairEverywhere()
    {
        IReadOnlyList<PostExtractionWant> wanted =
        [
            new() { SubjectType = "listing", Domain = "real-estate", ContainerId = TenantA },
            new() { SubjectType = "event", Domain = "style-fashion" },
        ];
        PostTagsDomain[] flat = [new("real-estate/apartments", true)];
        PostTagsDomain[] fashion = [new("style-fashion", true)];

        PostExtractionDemand.Match(wanted, TenantA, "listing", flat).Should().Be("extract-listing");
        PostExtractionDemand.Match(wanted, TenantB, "listing", flat).Should().BeNull("tenant A's pair buys nothing in tenant B's container");
        PostExtractionDemand.Match(wanted, Pool, "listing", flat).Should().BeNull("nor in the pool");
        foreach (var container in new[] { TenantA, TenantB, Pool })
            PostExtractionDemand.Match(wanted, container, "event", fashion).Should().Be("extract-event", "a configured pair applies in every container");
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
