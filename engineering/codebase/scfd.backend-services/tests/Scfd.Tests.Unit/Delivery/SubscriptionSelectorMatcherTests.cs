using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Delivery;

public sealed class SubscriptionSelectorMatcherTests
{
    private static readonly Guid PostPublisherId = Guid.Parse("0f000000-0000-0000-0000-000000000001");
    private static readonly Guid PostSourceId = Guid.Parse("0f000000-0000-0000-0000-000000000002");
    private static readonly Guid OtherPostSourceId = Guid.Parse("0f000000-0000-0000-0000-000000000003");
    private static readonly Guid PipelineId = Guid.Parse("0f000000-0000-0000-0000-000000000004");
    private static readonly Guid LinkId = Guid.Parse("0f000000-0000-0000-0000-000000000011");
    private static readonly Guid OtherLinkId = Guid.Parse("0f000000-0000-0000-0000-000000000012");
    private static readonly IReadOnlyDictionary<Guid, SelectorSection> NoSections = new Dictionary<Guid, SelectorSection>();
    private static readonly IReadOnlyDictionary<string, string> NoContext = new Dictionary<string, string>();

    private static readonly DeliveryEventType[] LifecycleTypes =
    [
        DeliveryEventType.LinkState, DeliveryEventType.PostMerged, DeliveryEventType.PostUnmerged,
        DeliveryEventType.PostPurged, DeliveryEventType.PostRelisted,
    ];

    private static readonly DeliveryEventType[] ContentTypes = [DeliveryEventType.PostNew, DeliveryEventType.PostChanged, DeliveryEventType.PostExtracted];

    [Fact]
    public void Evaluate_ShouldMatch_WhenTypeAndDomainAgree()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/high-fashion", "domain:style-fashion"));

        Expect(result, SelectorVerdict.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldReadTheMostSpecificNode_WhenAncestorsAreTagged()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion", "domain:style-fashion/beauty"));

        Expect(result, SelectorVerdict.NoMatch, "except:style-fashion/beauty");
    }

    [Fact]
    public void Evaluate_ShouldHoldABeautyExpo_WhenNoClothingTopic()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "topic:cosmetics", "topic:skin-care"));

        Expect(result, SelectorVerdict.NoMatch, "except:style-fashion/beauty");
    }

    [Fact]
    public void Evaluate_ShouldPassABeautyExpo_WhenAClothingTopicMatches()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "topic:cosmetics", "topic:fashion-show"));

        Expect(result, SelectorVerdict.Match, "type:event", "topic:fashion-show");
    }

    [Fact]
    public void Evaluate_ShouldPassABeautyExpo_WhenAClothingNodeSitsBesideIt()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "domain:style-fashion/womens-fashion"));

        Expect(result, SelectorVerdict.Match, "type:event", "domain:style-fashion");
    }

    [Theory]
    [InlineData("designer-clothing", "clothing", true)]
    [InlineData("family-fashion-show", "fashion-show", true)]
    [InlineData("textiles", "textile", false)]
    [InlineData("clothingstore", "clothing", false)]
    [InlineData("show-fashion", "fashion-show", false)]
    [InlineData("fashion-big-show", "fashion-show", false)]
    public void Evaluate_ShouldMatchWholeTokens_InCompoundTopics(string topic, string term, bool matches)
    {
        var selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event], Topics = [term] };

        var result = Judge(selector, Post("type:event", "topic:" + topic));

        if (matches)
            Expect(result, SelectorVerdict.Match, "type:event", "topic:" + term);
        else
            Expect(result, SelectorVerdict.NoMatch, "no-subject");
        SelectorRules.IsTokenMatch(topic, term).Should().Be(matches);
    }

    [Fact]
    public void Evaluate_ShouldBePending_WhenUntagged()
    {
        Expect(Judge(Fashion(), Post()), SelectorVerdict.Pending, "untagged");
    }

    [Fact]
    public void Evaluate_ShouldReadOnlyTheAnswerTiers_ModelAndRule()
    {
        var mapped = Post(PostKind.Event, [new PostTag { Tag = "type:event", Tier = ExtractionTier.Deterministic }, new PostTag { Tag = "domain:style-fashion", Tier = ExtractionTier.Deterministic }]);

        Expect(Judge(Fashion(), mapped), SelectorVerdict.Pending, "untagged");
    }

    [Fact]
    public void Evaluate_ShouldReadTheTagsASectionImplies_AsItReadsTheModels()
    {
        var implied = Post(PostKind.Listing, [
            new PostTag { Tag = "type:listing", Tier = ExtractionTier.Rules, Version = "section-implied@1" },
            new PostTag { Tag = "domain:real-estate/apartments", Tier = ExtractionTier.Rules, Version = "section-implied@1" },
            new PostTag { Tag = "domain:real-estate", Tier = ExtractionTier.Rules, Version = "section-implied@1" }]);

        Expect(Judge(new SubscriptionSelector { SubjectTypes = [SubjectType.Listing] }, implied), SelectorVerdict.Match, "type:listing");
        Expect(Judge(new SubscriptionSelector { SubjectTypes = [SubjectType.Listing], Domains = [new SelectorDomain { Key = "real-estate" }] }, implied),
            SelectorVerdict.Match, "type:listing", "domain:real-estate");
        Expect(Judge(Fashion(), implied), SelectorVerdict.NoMatch, "no-type:listing");
    }

    [Fact]
    public void Evaluate_ShouldBePending_WhenTheTypeIsUnsure()
    {
        Expect(Judge(Fashion(), Post("domain:style-fashion/high-fashion")), SelectorVerdict.Pending, "unsure-type");
    }

    [Theory]
    [InlineData("listing")]
    [InlineData("none")]
    public void Evaluate_ShouldRefuseOtherSubjectTypes(string type)
    {
        Expect(Judge(Fashion(), Post("type:" + type, "domain:style-fashion")), SelectorVerdict.NoMatch, "no-type:" + type);
    }

    [Fact]
    public void Evaluate_ShouldVetoExcludedDomainsAndTopics()
    {
        var selector = Fashion() with { ExcludeDomains = ["sports"], ExcludeTopics = ["marathon"] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "domain:sports/running")), SelectorVerdict.NoMatch, "exclude-domain:sports");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "topic:city-marathon")), SelectorVerdict.NoMatch, "exclude-topic:marathon");
    }

    [Fact]
    public void Evaluate_ShouldVetoAnExcludedTimeframe()
    {
        var selector = Fashion() with { ExcludeTimeframes = [PostTimeframe.Past] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:past")), SelectorVerdict.NoMatch, "exclude-timeframe:past");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:upcoming")), SelectorVerdict.Match, "type:event", "domain:style-fashion");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:unsure")), SelectorVerdict.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldIgnoreTheTimeframe_WhenNoTagCarriesIt()
    {
        var selector = Fashion() with { ExcludeTimeframes = [PostTimeframe.Past, PostTimeframe.Evergreen] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion")), SelectorVerdict.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldCountAnExcludedTimeframeAsATagClause()
    {
        var selector = new SubscriptionSelector { ExcludeTimeframes = [PostTimeframe.Past] };

        Expect(Judge(selector, Post()), SelectorVerdict.Pending, "untagged");
        Expect(Judge(selector, Post("timeframe:past")), SelectorVerdict.NoMatch, "exclude-timeframe:past");
        var passing = Judge(selector, Post("domain:style-fashion", "timeframe:upcoming"));
        Expect(passing, SelectorVerdict.Match);
    }

    [Fact]
    public void Evaluate_ShouldNeedAnEventKind_ForTheEventSchema()
    {
        var news = Post(PostKind.News, [Small("type:event"), Small("domain:style-fashion")]);

        Expect(Judge(Fashion(), news, PostEnvelopeConstants.EventSchema), SelectorVerdict.NoMatch, "no-schema");
        Expect(Judge(Fashion(), news, schema: null), SelectorVerdict.Match, "type:event", "domain:style-fashion");
        Expect(Judge(Fashion(), Post(null, [Small("type:event")]), PostEnvelopeConstants.EventSchema), SelectorVerdict.NoMatch, "no-schema");
    }

    [Fact]
    public void Evaluate_ShouldLetExcludeWin()
    {
        var selector = Fashion() with
        {
            PostSources = new SelectorPostSources { Include = [new() { PostPublisherId = PostPublisherId }], Exclude = [new() { PostSourceId = PostSourceId }] },
        };

        var result = Judge(selector, Post("type:event", "domain:style-fashion"));

        Expect(result, SelectorVerdict.NoMatch, "no-post-source");
        result.Context.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldRefuseALink_ThatNoIncludeNames()
    {
        var selector = Fashion() with { PostSources = new SelectorPostSources { Include = [new() { PostPublisherId = Guid.NewGuid() }] } };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion")), SelectorVerdict.NoMatch, "no-post-source");
    }

    [Fact]
    public void Evaluate_ShouldMatchASectionRef_OnlyInsideItsPathScope()
    {
        var sections = new Dictionary<Guid, SelectorSection>
        {
            [PipelineId] = new(PipelineId, PostSourceId, new PipelineScope { Url = "https://example.test/events", IsRestrictedToPath = true }),
        };
        var selector = Fashion() with { PostSources = new SelectorPostSources { Include = [new() { PipelineId = PipelineId }] } };
        var inside = Post("type:event", "domain:style-fashion");
        var outside = inside with { Links = [new SelectorLink(LinkId, PostSourceId, PostPublisherId, "https://example.test/news/1")] };

        Expect(Judge(selector, inside, sections: sections), SelectorVerdict.Match, "type:event", "domain:style-fashion");
        Expect(Judge(selector, outside, sections: sections), SelectorVerdict.NoMatch, "no-post-source");
        Expect(Judge(selector, inside, sections: NoSections), SelectorVerdict.NoMatch, "no-post-source");
    }

    [Fact]
    public void Evaluate_ShouldMergeRefContexts_PublisherThenPostSourceThenSection()
    {
        var sections = new Dictionary<Guid, SelectorSection>
        {
            [PipelineId] = new(PipelineId, PostSourceId, new PipelineScope()),
        };
        var selector = Fashion() with
        {
            PostSources = new SelectorPostSources
            {
                Include =
                [
                    new() { PipelineId = PipelineId, Context = Context(("d", "section")) },
                    new() { PostSourceId = PostSourceId, Context = Context(("c", "source"), ("d", "source"), ("e", "first")) },
                    new() { PostSourceId = PostSourceId, Context = Context(("e", "second")) },
                    new() { PostPublisherId = PostPublisherId, Context = Context(("b", "publisher"), ("c", "publisher"), ("d", "publisher")) },
                    new() { PostPublisherId = Guid.NewGuid(), Context = Context(("z", "elsewhere")) },
                ],
            },
        };

        var result = Judge(selector, Post("type:event", "domain:style-fashion"), sections: sections,
            subscriptionContext: Context(("a", "subscription"), ("b", "subscription"), ("c", "subscription"), ("d", "subscription")));

        Expect(result, SelectorVerdict.Match, "type:event", "domain:style-fashion");
        result.Context.Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["a"] = "subscription", ["b"] = "publisher", ["c"] = "source", ["d"] = "section", ["e"] = "second",
        });
    }

    [Fact]
    public void Evaluate_ShouldTakeTheContextFromThePrimaryLink_WhenItIsEligible()
    {
        var selector = new SubscriptionSelector
        {
            PostSources = new SelectorPostSources
            {
                Include =
                [
                    new() { PostSourceId = PostSourceId, Context = Context(("kind", "first")) },
                    new() { PostSourceId = OtherPostSourceId, Context = Context(("kind", "second")) },
                ],
                Exclude = [],
            },
        };
        var links = new[] { new SelectorLink(LinkId, PostSourceId, PostPublisherId, "https://a.test/1"), new SelectorLink(OtherLinkId, OtherPostSourceId, Guid.Empty, "https://b.test/1") };
        var post = Post() with { Links = links };

        Judge(selector, post with { PrimaryLinkId = OtherLinkId }).Context["kind"].Should().Be("second");
        Judge(selector, post with { PrimaryLinkId = null }).Context["kind"].Should().Be("first");
        Judge(selector, post with { PrimaryLinkId = Guid.NewGuid() }).Context["kind"].Should().Be("first");
        var withoutSecond = selector with { PostSources = selector.PostSources with { Exclude = [new() { PostSourceId = OtherPostSourceId }] } };
        Judge(withoutSecond, post with { PrimaryLinkId = OtherLinkId }).Context["kind"].Should().Be("first");
    }

    [Fact]
    public void Evaluate_ShouldMatchOnPostSourcesAlone_WhenNoTagClause()
    {
        var selector = new SubscriptionSelector { PostSources = new SelectorPostSources { Include = [new() { PostPublisherId = PostPublisherId, Context = Context(("defaultKind", "exhibition")) }] } };

        var result = Judge(selector, Post());

        Expect(result, SelectorVerdict.Match, "postSources");
        result.Context["defaultKind"].Should().Be("exhibition");
    }

    [Fact]
    public void Choose_ShouldAppendPostNew_WhenUnseenAndMatching()
    {
        foreach (DeliveryEventType type in ContentTypes)
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdict.Match, wasSeen: false, isUnmatched: false, isStateUpdated: false)
                .Should().Be(DeliveryEventType.PostNew, "{0} is a content write", type);
    }

    [Theory]
    [InlineData(DeliveryEventType.LinkState)]
    [InlineData(DeliveryEventType.PostMerged)]
    [InlineData(DeliveryEventType.PostUnmerged)]
    [InlineData(DeliveryEventType.PostPurged)]
    [InlineData(DeliveryEventType.PostRelisted)]
    public void Choose_ShouldAppendNothing_WhenUnseenAndLifecycle(DeliveryEventType type)
    {
        foreach (var verdict in Enum.GetValues<SelectorVerdict>())
            SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: false, isUnmatched: false, isStateUpdated: true)
                .Should().BeNull($"{type} with {verdict}");
    }

    [Theory]
    [InlineData(SelectorVerdict.NoMatch)]
    [InlineData(SelectorVerdict.Pending)]
    public void Choose_ShouldAppendNothing_WhenUnseenAndNotMatching(SelectorVerdict verdict)
    {
        foreach (DeliveryEventType type in ContentTypes.Concat(LifecycleTypes))
            SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: false, isUnmatched: false, isStateUpdated: true)
                .Should().BeNull("an unseen post is not admitted by {0}", type);
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesOwnType_WhenSeenAndMatching()
    {
        foreach (DeliveryEventType type in ContentTypes.Concat(LifecycleTypes))
            foreach (bool unmatched in new[] { false, true })
                SubscriptionSelectorMatcher.Choose(type, SelectorVerdict.Match, wasSeen: true, unmatched, isStateUpdated: false)
                    .Should().Be(type, $"{type}, unmatched {unmatched}");
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesOwnType_WhenSeenAndLifecycle()
    {
        foreach (DeliveryEventType type in LifecycleTypes)
            foreach (var verdict in Enum.GetValues<SelectorVerdict>())
                foreach (bool unmatched in new[] { false, true })
                    SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: true, unmatched, isStateUpdated: false)
                        .Should().Be(type, $"{type}, {verdict}, unmatched {unmatched}");
    }

    [Theory]
    [InlineData(SelectorVerdict.NoMatch)]
    [InlineData(SelectorVerdict.Pending)]
    public void Choose_ShouldAppendNothing_WhenTheNewestContentRecordIsUnmatched(SelectorVerdict verdict)
    {
        foreach (DeliveryEventType type in ContentTypes)
            foreach (bool stateChanged in new[] { false, true })
                SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: true, isUnmatched: true, stateChanged)
                    .Should().BeNull($"{type}, state changed {stateChanged}");
    }

    [Fact]
    public void Choose_ShouldAppendPostUnmatched_WhenAHeldPostStopsMatching()
    {
        foreach (DeliveryEventType type in ContentTypes)
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdict.NoMatch, wasSeen: true, isUnmatched: false, isStateUpdated: false)
                .Should().Be(DeliveryEventType.PostUnmatched, "{0} fails the selector", type);
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesType_OnlyWhenAPendingPostChangedState()
    {
        foreach (DeliveryEventType type in ContentTypes)
        {
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdict.Pending, wasSeen: true, isUnmatched: false, isStateUpdated: true).Should().Be(type);
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdict.Pending, wasSeen: true, isUnmatched: false, isStateUpdated: false).Should().BeNull();
        }
    }

    private static void Expect(SelectorEvaluation result, SelectorVerdict verdict, params string[] clauses)
    {
        result.Verdict.Should().Be(verdict);
        result.Clauses.Should().Equal(clauses);
    }

    private static SelectorEvaluation Judge(SubscriptionSelector selector, SelectorPostFacts post, string? schema = null,
        IReadOnlyDictionary<Guid, SelectorSection>? sections = null, IReadOnlyDictionary<string, string>? subscriptionContext = null) =>
        SubscriptionSelectorMatcher.Evaluate(selector, post, sections ?? NoSections, schema, subscriptionContext ?? NoContext);

    /// <summary>Ocharo's shape: events under fashion without beauty, apparel industry, and clothing topics.</summary>
    private static SubscriptionSelector Fashion() => new()
    {
        SubjectTypes = [SubjectType.Event],
        Domains =
        [
            new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] },
            new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" },
        ],
        Topics = ["textile", "clothing", "fashion-show", "fashion-week", "runway"],
    };

    private static SelectorPostFacts Post(params string[] tags) => Post(PostKind.Event, tags.Select(Small).ToArray());

    private static SelectorPostFacts Post(PostKind? kind, IReadOnlyList<PostTag> tags) => new()
    {
        Envelope = new PostEnvelope
        {
            Kind = kind, Title = "A post", Tags = tags, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        },
        Links = [new SelectorLink(LinkId, PostSourceId, PostPublisherId, "https://example.test/events/1")],
        PrimaryLinkId = LinkId,
    };

    private static PostTag Small(string tag) => new() { Tag = tag, Tier = ExtractionTier.SmallModel };

    private static Dictionary<string, string> Context(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
}
