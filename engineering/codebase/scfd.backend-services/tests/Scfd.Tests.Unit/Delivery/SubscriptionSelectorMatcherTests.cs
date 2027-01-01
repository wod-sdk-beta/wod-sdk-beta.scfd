using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Delivery;

public sealed class SubscriptionSelectorMatcherTests
{
    private static readonly Guid ContentPublisherId = Guid.Parse("0f000000-0000-0000-0000-000000000001");
    private static readonly Guid ContentSourceId = Guid.Parse("0f000000-0000-0000-0000-000000000002");
    private static readonly Guid OtherContentSourceId = Guid.Parse("0f000000-0000-0000-0000-000000000003");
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

        Expect(result, SelectorVerdictType.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldReadTheMostSpecificNode_WhenAncestorsAreTagged()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion", "domain:style-fashion/beauty"));

        Expect(result, SelectorVerdictType.NoMatch, "except:style-fashion/beauty");
    }

    [Fact]
    public void Evaluate_ShouldHoldABeautyExpo_WhenNoClothingTopic()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "topic:cosmetics", "topic:skin-care"));

        Expect(result, SelectorVerdictType.NoMatch, "except:style-fashion/beauty");
    }

    [Fact]
    public void Evaluate_ShouldPassABeautyExpo_WhenAClothingTopicMatches()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "topic:cosmetics", "topic:fashion-show"));

        Expect(result, SelectorVerdictType.Match, "type:event", "topic:fashion-show");
    }

    [Fact]
    public void Evaluate_ShouldPassABeautyExpo_WhenAClothingNodeSitsBesideIt()
    {
        var result = Judge(Fashion(), Post("type:event", "domain:style-fashion/beauty", "domain:style-fashion/womens-fashion"));

        Expect(result, SelectorVerdictType.Match, "type:event", "domain:style-fashion");
    }

    [Theory]
    [InlineData("designer-clothing", "clothing", true)]
    [InlineData("family-fashion-show", "fashion-show", true)]
    [InlineData("textiles", "textile", false)]
    [InlineData("clothingstore", "clothing", false)]
    [InlineData("show-fashion", "fashion-show", false)]
    [InlineData("fashion-big-show", "fashion-show", false)]
    public void Evaluate_ShouldMatchWholeTokens_InCompoundTopics(
        string topic,
        string term,
        bool matches)
    {
        var selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event], Topics = [term] };

        var result = Judge(selector, Post("type:event", "topic:" + topic));

        if (matches)
            Expect(result, SelectorVerdictType.Match, "type:event", "topic:" + term);
        else
            Expect(result, SelectorVerdictType.NoMatch, "no-subject");
        SelectorRules.IsTokenMatch(topic, term).Should().Be(matches);
    }

    [Fact]
    public void Evaluate_ShouldBePending_WhenUntagged()
    {
        Expect(Judge(Fashion(), Post()), SelectorVerdictType.Pending, "untagged");
    }

    [Fact]
    public void Evaluate_ShouldReadOnlyTheAnswerTiers_ModelAndRule()
    {
        var mapped = Post(PostType.Event, [new PostTag { Tag = "type:event", TierLevel = ExtractionTierLevel.Deterministic }, new PostTag { Tag = "domain:style-fashion", TierLevel = ExtractionTierLevel.Deterministic }]);

        Expect(Judge(Fashion(), mapped), SelectorVerdictType.Pending, "untagged");
    }

    [Fact]
    public void Evaluate_ShouldReadTheTagsASectionImplies_AsItReadsTheModels()
    {
        var implied = Post(PostType.Listing, [
            new PostTag { Tag = "type:listing", TierLevel = ExtractionTierLevel.Rules, Version = "section-implied@1" },
            new PostTag { Tag = "domain:real-estate/apartments", TierLevel = ExtractionTierLevel.Rules, Version = "section-implied@1" },
            new PostTag { Tag = "domain:real-estate", TierLevel = ExtractionTierLevel.Rules, Version = "section-implied@1" }]);

        Expect(Judge(new SubscriptionSelector { SubjectTypes = [SubjectType.Listing] }, implied), SelectorVerdictType.Match, "type:listing");
        Expect(Judge(new SubscriptionSelector { SubjectTypes = [SubjectType.Listing], Domains = [new SelectorDomain { Key = "real-estate" }] }, implied),
            SelectorVerdictType.Match, "type:listing", "domain:real-estate");
        Expect(Judge(Fashion(), implied), SelectorVerdictType.NoMatch, "no-type:listing");
    }

    [Fact]
    public void Evaluate_ShouldBePending_WhenTheTypeIsUnsure()
    {
        Expect(Judge(Fashion(), Post("domain:style-fashion/high-fashion")), SelectorVerdictType.Pending, "unsure-type");
    }

    [Theory]
    [InlineData("listing")]
    [InlineData("none")]
    public void Evaluate_ShouldRefuseOtherSubjectTypes(string type)
    {
        Expect(Judge(Fashion(), Post("type:" + type, "domain:style-fashion")), SelectorVerdictType.NoMatch, "no-type:" + type);
    }

    [Fact]
    public void Evaluate_ShouldVetoExcludedDomainsAndTopics()
    {
        var selector = Fashion() with { ExcludeDomains = ["sports"], ExcludeTopics = ["marathon"] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "domain:sports/running")), SelectorVerdictType.NoMatch, "exclude-domain:sports");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "topic:city-marathon")), SelectorVerdictType.NoMatch, "exclude-topic:marathon");
    }

    [Fact]
    public void Evaluate_ShouldVetoAnExcludedTimeframe()
    {
        var selector = Fashion() with { ExcludeTimeframes = [PostTimeframeType.Past] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:past")), SelectorVerdictType.NoMatch, "exclude-timeframe:past");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:upcoming")), SelectorVerdictType.Match, "type:event", "domain:style-fashion");
        Expect(Judge(selector, Post("type:event", "domain:style-fashion", "timeframe:unsure")), SelectorVerdictType.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldIgnoreTheTimeframe_WhenNoTagCarriesIt()
    {
        var selector = Fashion() with { ExcludeTimeframes = [PostTimeframeType.Past, PostTimeframeType.Evergreen] };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion")), SelectorVerdictType.Match, "type:event", "domain:style-fashion");
    }

    [Fact]
    public void Evaluate_ShouldCountAnExcludedTimeframeAsATagClause()
    {
        var selector = new SubscriptionSelector { ExcludeTimeframes = [PostTimeframeType.Past] };

        Expect(Judge(selector, Post()), SelectorVerdictType.Pending, "untagged");
        Expect(Judge(selector, Post("timeframe:past")), SelectorVerdictType.NoMatch, "exclude-timeframe:past");
        var passing = Judge(selector, Post("domain:style-fashion", "timeframe:upcoming"));
        Expect(passing, SelectorVerdictType.Match);
    }

    [Fact]
    public void Evaluate_ShouldNeedAnEventKind_ForTheEventSchema()
    {
        var news = Post(PostType.News, [Small("type:event"), Small("domain:style-fashion")]);

        Expect(Judge(Fashion(), news, PostEnvelopeConstants.EventSchema), SelectorVerdictType.NoMatch, "no-schema");
        Expect(Judge(Fashion(), news, schema: null), SelectorVerdictType.Match, "type:event", "domain:style-fashion");
        Expect(Judge(Fashion(), Post(null, [Small("type:event")]), PostEnvelopeConstants.EventSchema), SelectorVerdictType.NoMatch, "no-schema");
    }

    [Fact]
    public void Evaluate_ShouldLetExcludeWin()
    {
        var selector = Fashion() with
        {
            ContentSources = new SelectorContentSources { Include = [new() { ContentPublisherId = ContentPublisherId }], Exclude = [new() { ContentSourceId = ContentSourceId }] },
        };

        var result = Judge(selector, Post("type:event", "domain:style-fashion"));

        Expect(result, SelectorVerdictType.NoMatch, "no-content-source");
        result.Context.Should().BeEmpty();
    }

    [Fact]
    public void Evaluate_ShouldRefuseALink_ThatNoIncludeNames()
    {
        var selector = Fashion() with { ContentSources = new SelectorContentSources { Include = [new() { ContentPublisherId = Guid.NewGuid() }] } };

        Expect(Judge(selector, Post("type:event", "domain:style-fashion")), SelectorVerdictType.NoMatch, "no-content-source");
    }

    [Fact]
    public void Evaluate_ShouldMatchASectionRef_OnlyForALinkItsPipelineFound()
    {
        var sections = new Dictionary<Guid, SelectorSection> { [PipelineId] = new(PipelineId, new HashSet<Guid> { LinkId }) };
        var selector = Fashion() with { ContentSources = new SelectorContentSources { Include = [new() { PipelineId = PipelineId }] } };
        var found = Post("type:event", "domain:style-fashion");
        var sibling = found with { Links = [new SelectorLink(OtherLinkId, ContentSourceId, ContentPublisherId, "https://example.test/events/2")] };

        Expect(Judge(selector, found, sections: sections), SelectorVerdictType.Match, "type:event", "domain:style-fashion");
        Expect(Judge(selector, sibling, sections: sections), SelectorVerdictType.NoMatch, "no-content-source");
        Expect(Judge(selector, found, sections: NoSections), SelectorVerdictType.NoMatch, "no-content-source");
    }

    [Fact]
    public void Evaluate_ShouldTakeTheLaterSectionsContext_WhenBothPipelinesFoundTheLink()
    {
        var other = Guid.NewGuid();
        var sections = new Dictionary<Guid, SelectorSection>
        {
            [PipelineId] = new(PipelineId, new HashSet<Guid> { LinkId }), [other] = new(other, new HashSet<Guid> { LinkId }),
        };

        SubscriptionSelector Selector(Guid first, Guid second)
        {
            return Fashion() with
            {
                ContentSources = new SelectorContentSources { Include = [Section(first), Section(second)] },
            };
        }

        static SelectorContentSourceRef Section(Guid id)
        {
            return new() { PipelineId = id, Context = Context(("found", id.ToString())) };
        }

        var post = Post("type:event", "domain:style-fashion");

        Judge(Selector(PipelineId, other), post, sections: sections).Context["found"].Should().Be(other.ToString());
        Judge(Selector(other, PipelineId), post, sections: sections).Context["found"].Should().Be(PipelineId.ToString());
    }

    [Fact]
    public void Evaluate_ShouldMergeRefContexts_PublisherThenContentSourceThenSection()
    {
        var sections = new Dictionary<Guid, SelectorSection>
        {
            [PipelineId] = new(PipelineId, new HashSet<Guid> { LinkId }),
        };
        var selector = Fashion() with
        {
            ContentSources = new SelectorContentSources
            {
                Include =
                [
                    new() { PipelineId = PipelineId, Context = Context(("d", "section")) },
                    new() { ContentSourceId = ContentSourceId, Context = Context(("c", "source"), ("d", "source"), ("e", "first")) },
                    new() { ContentSourceId = ContentSourceId, Context = Context(("e", "second")) },
                    new() { ContentPublisherId = ContentPublisherId, Context = Context(("b", "publisher"), ("c", "publisher"), ("d", "publisher")) },
                    new() { ContentPublisherId = Guid.NewGuid(), Context = Context(("z", "elsewhere")) },
                ],
            },
        };

        var result = Judge(selector, Post("type:event", "domain:style-fashion"), sections: sections,
            subscriptionContext: Context(("a", "subscription"), ("b", "subscription"), ("c", "subscription"), ("d", "subscription")));

        Expect(result, SelectorVerdictType.Match, "type:event", "domain:style-fashion");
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
            ContentSources = new SelectorContentSources
            {
                Include =
                [
                    new() { ContentSourceId = ContentSourceId, Context = Context(("kind", "first")) },
                    new() { ContentSourceId = OtherContentSourceId, Context = Context(("kind", "second")) },
                ],
                Exclude = [],
            },
        };
        var links = new[] { new SelectorLink(LinkId, ContentSourceId, ContentPublisherId, "https://a.test/1"), new SelectorLink(OtherLinkId, OtherContentSourceId, Guid.Empty, "https://b.test/1") };
        var post = Post() with { Links = links };

        Judge(selector, post with { PrimaryLinkId = OtherLinkId }).Context["kind"].Should().Be("second");
        Judge(selector, post with { PrimaryLinkId = null }).Context["kind"].Should().Be("first");
        Judge(selector, post with { PrimaryLinkId = Guid.NewGuid() }).Context["kind"].Should().Be("first");
        var withoutSecond = selector with { ContentSources = selector.ContentSources with { Exclude = [new() { ContentSourceId = OtherContentSourceId }] } };
        Judge(withoutSecond, post with { PrimaryLinkId = OtherLinkId }).Context["kind"].Should().Be("first");
    }

    [Fact]
    public void Evaluate_ShouldMatchOnContentSourcesAlone_WhenNoTagClause()
    {
        var selector = new SubscriptionSelector { ContentSources = new SelectorContentSources { Include = [new() { ContentPublisherId = ContentPublisherId, Context = Context(("defaultKind", "exhibition")) }] } };

        var result = Judge(selector, Post());

        Expect(result, SelectorVerdictType.Match, "contentSources");
        result.Context["defaultKind"].Should().Be("exhibition");
    }

    [Fact]
    public void Choose_ShouldAppendPostNew_WhenUnseenAndMatching()
    {
        foreach (DeliveryEventType type in ContentTypes)
            foreach (var status in new[] { PostStatus.Live, PostStatus.Suspect })
                SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Match, wasSeen: false, isUnmatched: false, isStateUpdated: false, status, isReturning: false)
                    .Should().Be(DeliveryEventType.PostNew, "{0} is a content write of a {1} post", type, status);
    }

    [Fact]
    public void Choose_ShouldAppendNothing_WhenAnUnseenPostIsGoneOrMerged()
    {
        foreach (DeliveryEventType type in ContentTypes.Concat(LifecycleTypes))
            foreach (PostStatus? status in new PostStatus?[] { PostStatus.Gone, null })
                SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Match, wasSeen: false, isUnmatched: false, isStateUpdated: true, status, isReturning: true)
                    .Should().BeNull("{0} announces no post that is not there to read", type);
    }

    [Theory]
    [InlineData(DeliveryEventType.LinkState)]
    [InlineData(DeliveryEventType.PostMerged)]
    [InlineData(DeliveryEventType.PostUnmerged)]
    [InlineData(DeliveryEventType.PostPurged)]
    [InlineData(DeliveryEventType.PostRelisted)]
    public void Choose_ShouldAppendNothing_WhenUnseenAndLifecycle(DeliveryEventType type)
    {
        foreach (var verdict in Enum.GetValues<SelectorVerdictType>())
            SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: false, isUnmatched: false, isStateUpdated: true, PostStatus.Suspect, isReturning: true)
                .Should().BeNull($"{type} with {verdict} leaves the post not live");
    }

    [Fact]
    public void Choose_ShouldAppendPostNew_OnlyWhenALifecycleWriteBringsTheUnseenPostBackLive()
    {
        foreach (DeliveryEventType type in LifecycleTypes)
            foreach (bool isReturning in new[] { true, false })
                SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Match, wasSeen: false, isUnmatched: false, isStateUpdated: true, PostStatus.Live, isReturning)
                    .Should().Be(isReturning ? DeliveryEventType.PostNew : null, "{0}, brought the post back: {1}", type, isReturning);
    }

    [Theory]
    [InlineData(SelectorVerdictType.NoMatch)]
    [InlineData(SelectorVerdictType.Pending)]
    public void Choose_ShouldAppendNothing_WhenUnseenAndNotMatching(SelectorVerdictType verdict)
    {
        foreach (DeliveryEventType type in ContentTypes.Concat(LifecycleTypes))
            SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: false, isUnmatched: false, isStateUpdated: true, PostStatus.Live, isReturning: true)
                .Should().BeNull("an unseen post is not admitted by {0}", type);
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesOwnType_WhenSeenAndMatching()
    {
        foreach (DeliveryEventType type in ContentTypes.Concat(LifecycleTypes))
            foreach (bool unmatched in new[] { false, true })
                SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Match, wasSeen: true, unmatched, isStateUpdated: false, PostStatus.Live, isReturning: false)
                    .Should().Be(type, $"{type}, unmatched {unmatched}");
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesOwnType_WhenSeenAndLifecycle()
    {
        foreach (DeliveryEventType type in LifecycleTypes)
            foreach (var verdict in Enum.GetValues<SelectorVerdictType>())
                foreach (bool unmatched in new[] { false, true })
                    SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: true, unmatched, isStateUpdated: false, PostStatus.Live, isReturning: false)
                        .Should().Be(type, $"{type}, {verdict}, unmatched {unmatched}");
    }

    [Theory]
    [InlineData(SelectorVerdictType.NoMatch)]
    [InlineData(SelectorVerdictType.Pending)]
    public void Choose_ShouldAppendNothing_WhenTheNewestContentRecordIsUnmatched(SelectorVerdictType verdict)
    {
        foreach (DeliveryEventType type in ContentTypes)
            foreach (bool stateChanged in new[] { false, true })
                SubscriptionSelectorMatcher.Choose(type, verdict, wasSeen: true, isUnmatched: true, stateChanged, PostStatus.Live, isReturning: false)
                    .Should().BeNull($"{type}, state changed {stateChanged}");
    }

    [Fact]
    public void Choose_ShouldAppendPostUnmatched_WhenAHeldPostStopsMatching()
    {
        foreach (DeliveryEventType type in ContentTypes)
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.NoMatch, wasSeen: true, isUnmatched: false, isStateUpdated: false, PostStatus.Live, isReturning: false)
                .Should().Be(DeliveryEventType.PostUnmatched, "{0} fails the selector", type);
    }

    [Fact]
    public void Choose_ShouldAppendTheWritesType_OnlyWhenAPendingPostChangedState()
    {
        foreach (DeliveryEventType type in ContentTypes)
        {
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Pending, wasSeen: true, isUnmatched: false, isStateUpdated: true, PostStatus.Live, isReturning: false).Should().Be(type);
            SubscriptionSelectorMatcher.Choose(type, SelectorVerdictType.Pending, wasSeen: true, isUnmatched: false, isStateUpdated: false, PostStatus.Live, isReturning: false).Should().BeNull();
        }
    }

    private static void Expect(
        SelectorEvaluation result,
        SelectorVerdictType verdict,
        params string[] clauses)
    {
        result.VerdictType.Should().Be(verdict);
        result.Clauses.Should().Equal(clauses);
    }

    private static SelectorEvaluation Judge(
        SubscriptionSelector selector,
        SelectorPostFacts post,
        string? schema = null,
        IReadOnlyDictionary<Guid, SelectorSection>? sections = null,
        IReadOnlyDictionary<string, string>? subscriptionContext = null)
    {
        return SubscriptionSelectorMatcher.Evaluate(selector, post, sections ?? NoSections, schema, subscriptionContext ?? NoContext);
    }

    /// <summary>Ocharo's shape: events under fashion without beauty, apparel industry, and clothing topics.</summary>
    private static SubscriptionSelector Fashion()
    {
        return new()
        {
            SubjectTypes = [SubjectType.Event],
            Domains =
            [
                new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] },
                new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" },
            ],
            Topics = ["textile", "clothing", "fashion-show", "fashion-week", "runway"],
        };
    }

    private static SelectorPostFacts Post(params string[] tags)
    {
        return Post(PostType.Event, tags.Select(Small).ToArray());
    }

    private static SelectorPostFacts Post(PostType? kind, IReadOnlyList<PostTag> tags)
    {
        return new()
        {
            Envelope = new PostEnvelope
            {
                Type = kind, Title = "A post", Tags = tags, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
            },
            Links = [new SelectorLink(LinkId, ContentSourceId, ContentPublisherId, "https://example.test/events/1")],
            PrimaryLinkId = LinkId,
        };
    }

    private static PostTag Small(string tag)
    {
        return new() { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel };
    }

    private static Dictionary<string, string> Context(params (string Key, string Value)[] pairs)
    {
        return pairs.ToDictionary(pair => pair.Key, pair => pair.Value);
    }
}
