using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

/// <summary>Ocharo's one selector, <c>ocharo-selector.json</c>: the shipped file resolved against fake post publishers and judged
/// by <see cref="SubscriptionSelectorMatcher"/>, so the clauses that decide each case are the ones a client's events carry.</summary>
public sealed class OcharoSelectorTests
{
    private static readonly Guid Container = Guid.Parse("00000000-0000-7000-8000-000000000001");

    /// <summary>The container's post publishers by registry id: the four publishers the file lists and Hunarmand, which it does not.</summary>
    private static readonly IReadOnlyDictionary<string, PostPublisherModel> PostPublishers = new[] { "afisha", "anons", "caex", "uzexpocentre", "hunarmand" }
        .Select((id, index) => (Id: id, PostPublisher: new PostPublisherModel
        {
            Id = Guid.Parse($"00000000-0000-7000-8000-0000000001{index:D2}"), Key = id,
            Name = OcharoPostSourceRegistry.Current.PostPublishers.Single(publisher => publisher.Id == id).Name,
            Description = "A test publisher.", IsRegistered = true, CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch,
        }))
        .ToDictionary(row => row.Id, row => row.PostPublisher);

    /// <summary>The shipped file's clauses with its publishers listed, not followed: the explicit form, which most tests below judge.</summary>
    private static readonly OcharoSelector Explicit = OcharoSelector.Current with { FollowRegistry = false };

    private static readonly SubscriptionSelector Resolved = Explicit.Resolve([.. PostPublishers.Values]).ValueOrThrow();

    /// <summary>The shipped file as it ships, following the registry, resolved over the same five publishers.</summary>
    private static readonly SubscriptionSelector Followed = OcharoSelector.Current.Resolve([.. PostPublishers.Values]).ValueOrThrow();

    [Fact]
    public void File_ShouldDeclareTheEventsSubscriptionFollowingTheRegistry_WithTheFourPublishersAsOverrides()
    {
        var file = OcharoSelector.Current;

        file.Format.Should().Be("ocharo-selector@1");
        file.Name.Should().Be("ocharo-events");
        file.Schema.Should().Be("wow2.event.v1");
        file.Context.Should().Equal(new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" });
        file.FollowRegistry.Should().BeTrue();
        file.PostSources.Select(source => source.PostPublisher).Should().Equal("afisha", "anons", "caex", "uzexpocentre");
        file.PostSources.Where(source => source.Context.Count > 0).Select(source => source.PostPublisher).Should().Equal("caex", "uzexpocentre");
        SelectorRules.IsName(file.Name).Should().BeTrue();
    }

    [Fact]
    public void Resolve_ShouldBindEachListedPublisher_AndAddTheRegistryNames()
    {
        var include = Resolved.PostSources.Include;

        include.Select(reference => reference.PostPublisherId).Should().Equal(PostPublishers["afisha"].Id, PostPublishers["anons"].Id, PostPublishers["caex"].Id, PostPublishers["uzexpocentre"].Id);
        include.Should().OnlyContain(reference => !reference.PostSourceId.HasValue && !reference.PipelineId.HasValue);
        Resolved.PostSources.Exclude.Should().BeEmpty();
        include[0].Context.Should().Equal(new Dictionary<string, string> { ["postPublisher"] = "afisha", ["sourceName"] = "Afisha Uzbekistan" },
            "Afisha keeps no defaultKind: its two pipelines share one source");
        include[2].Context.Should().Equal(new Dictionary<string, string>
            { ["defaultKind"] = "exhibition", ["postPublisher"] = "caex", ["sourceName"] = "CAEx Uzbekistan" });
        include[3].Context.Should().Equal(new Dictionary<string, string>
            { ["defaultKind"] = "trade-fair", ["postPublisher"] = "uzexpocentre", ["sourceName"] = "Uzexpocentre" });
    }

    [Fact]
    public void Resolve_ShouldMatchAPublisherByTheRegistrysNameWithoutRegardToCase()
    {
        var shouted = PostPublishers.Values.Select(publisher => publisher with { Name = publisher.Name.ToUpperInvariant() }).ToList();

        Explicit.Resolve(shouted).Should().BeOfType<Result<SubscriptionSelector>.Success>();
        OcharoSelector.Current.Resolve(shouted).ValueOrThrow().PostSources.Include.Should().HaveCount(5);
    }

    [Fact]
    public void Resolve_ShouldRefuseAPublisherTheContainerLacks()
    {
        var result = Explicit.Resolve([.. PostPublishers.Values.Where(publisher => publisher.Id != PostPublishers["caex"].Id)]);

        var failure = result.Should().BeOfType<Result<SubscriptionSelector>.Failure>().Subject;
        failure.Error.Message.Should().Be("Publisher caex is not provisioned in the Ocharo container; run setup with --publisher caex.");
    }

    [Fact]
    public void Resolve_WithoutFollowRegistry_ShouldLeaveOutAPublisherTheFileDoesNotList_AndRefuseAnEmptyContainer()
    {
        Resolved.PostSources.Include.Select(reference => reference.PostPublisherId).Should()
            .NotContain(PostPublishers["hunarmand"].Id, "the container holds Hunarmand but the explicit file does not list it");

        var failure = Explicit.Resolve([]).Should().BeOfType<Result<SubscriptionSelector>.Failure>().Subject;
        failure.Error.Message.Should().Be("Publisher afisha is not provisioned in the Ocharo container; run setup with --publisher afisha.");
    }

    [Fact]
    public void Resolve_WithFollowRegistry_ShouldBindEveryProvisionedPublisher_InRegistryRankOrder_KeepingTheOverrides()
    {
        // Out of rank order, with Teplo (rank 2) that the file does not list and a publisher the registry does not know.
        var stranger = new PostPublisherModel { Id = Guid.Parse("00000000-0000-7000-8000-000000000999"), Key = "not_a_publisher", Name = "Not a publisher", Description = "A test publisher.", IsRegistered = true, CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch };
        var container = new[] { "uzexpocentre", "teplo", "caex", "afisha", "hunarmand" }.Select(GroupOf).Append(stranger).ToList();

        var resolved = OcharoSelector.Current.Resolve(container).ValueOrThrow();

        var include = resolved.PostSources.Include;
        include.Select(reference => reference.Context["postPublisher"]).Should().Equal("hunarmand", "teplo", "afisha", "caex", "uzexpocentre");
        include.Select(reference => reference.PostPublisherId).Should().Equal(
            container[4].Id, container[1].Id, container[3].Id, container[2].Id, container[0].Id);
        include.Should().OnlyContain(reference => !reference.PostSourceId.HasValue && !reference.PipelineId.HasValue);
        include[0].Context.Should().Equal(new Dictionary<string, string>
            { ["postPublisher"] = "hunarmand", ["sourceName"] = "Hunarmand and Craftfair" }, "a followed publisher with no entry adds no defaults");
        include[1].Context.Should().Equal(new Dictionary<string, string>
            { ["postPublisher"] = "teplo", ["sourceName"] = "Teplo Store" });
        include[2].Context.Should().Equal(new Dictionary<string, string>
            { ["postPublisher"] = "afisha", ["sourceName"] = "Afisha Uzbekistan" });
        include[3].Context.Should().Equal(new Dictionary<string, string>
            { ["defaultKind"] = "exhibition", ["postPublisher"] = "caex", ["sourceName"] = "CAEx Uzbekistan" });
        include[4].Context.Should().Equal(new Dictionary<string, string>
            { ["defaultKind"] = "trade-fair", ["postPublisher"] = "uzexpocentre", ["sourceName"] = "Uzexpocentre" });
        resolved.PostSources.Exclude.Should().BeEmpty();
        (resolved with { PostSources = Resolved.PostSources }).Should().BeEquivalentTo(Resolved, "only the sources differ from the explicit form");
        SelectorRules.Validate(resolved).Should().BeNull();
    }

    [Fact]
    public void Resolve_ShouldMatchAPublisherByItsKey_NeverByItsName()
    {
        var renamed = PostPublishers["afisha"] with { Name = "Renamed here" };
        var namesake = PostPublishers["anons"] with { Key = "anons_by_hand" };

        var resolved = OcharoSelector.Current.Resolve([renamed, namesake]).ValueOrThrow();
        var listed = (Explicit with { PostSources = [.. Explicit.PostSources.Where(source => source.PostPublisher == "anons")] }).Resolve([namesake]);

        resolved.PostSources.Include.Should().ContainSingle().Which.PostPublisherId.Should().Be(renamed.Id);
        listed.Should().BeOfType<Result<SubscriptionSelector>.Failure>();
    }

    [Fact]
    public void Resolve_WithFollowRegistry_ShouldSkipAListedPublisherTheContainerLacks()
    {
        var resolved = OcharoSelector.Current.Resolve([PostPublishers["afisha"], PostPublishers["anons"]]).ValueOrThrow();

        resolved.PostSources.Include.Select(reference => reference.Context["postPublisher"]).Should().Equal("afisha", "anons");
    }

    [Fact]
    public void Resolve_WithFollowRegistry_ShouldNeedNoListedPublisher()
    {
        var bare = OcharoSelector.Current with { PostSources = [] };

        var resolved = bare.Resolve([PostPublishers["caex"], PostPublishers["afisha"]]).ValueOrThrow();

        resolved.PostSources.Include.Select(reference => reference.Context["postPublisher"]).Should().Equal("afisha", "caex");
        resolved.PostSources.Include.Should().OnlyContain(reference => !reference.Context.ContainsKey("defaultKind"));
    }

    [Fact]
    public void Resolve_WithFollowRegistry_ShouldRefuseAContainerWithNoRegistryPublisher()
    {
        var stranger = new PostPublisherModel { Id = Guid.Parse("00000000-0000-7000-8000-000000000999"), Key = "not_a_publisher", Name = "Not a publisher", Description = "A test publisher.", IsRegistered = true, CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch };

        foreach (IReadOnlyList<PostPublisherModel> container in new IReadOnlyList<PostPublisherModel>[] { [], [stranger] })
        {
            var failure = OcharoSelector.Current.Resolve(container).Should().BeOfType<Result<SubscriptionSelector>.Failure>().Subject;
            failure.Error.Message.Should().Be("No registry publisher is provisioned in the Ocharo container; run setup.");
        }
    }

    [Fact]
    public void Validate_ShouldAllowNoListedPublisher_OnlyWhenTheSelectorFollowsTheRegistry()
    {
        var bare = OcharoSelector.Current with { PostSources = [] };

        bare.Invoking(file => file.Validate()).Should().NotThrow();
        (bare with { FollowRegistry = false }).Invoking(file => file.Validate()).Should().Throw<InvalidOperationException>();
        Explicit.Invoking(file => file.Validate()).Should().NotThrow();
        (OcharoSelector.Current with { PostSources = [new() { PostPublisher = "afisha" }, new() { PostPublisher = "afisha" }] })
            .Invoking(file => file.Validate()).Should().Throw<InvalidOperationException>("a publisher is listed once");
        (OcharoSelector.Current with { PostSources = [new() { PostPublisher = "not_in_the_registry" }] })
            .Invoking(file => file.Validate()).Should().Throw<InvalidOperationException>("an override names a registry publisher");
    }

    [Fact]
    public void Selector_ShouldBeValid_AndStayAsItIsWhenNormalized()
    {
        SelectorRules.Validate(Resolved).Should().BeNull();
        SelectorRules.Normalize(Resolved).Should().BeEquivalentTo(Resolved, options => options.WithStrictOrdering());
        Resolved.SubjectTypes.Should().Equal(SubjectType.Event);
        Resolved.Domains.Select(domain => domain.Key).Should().Equal("style-fashion", "business-and-finance/industries/apparel-industry");
        Resolved.Domains[0].Except.Should().Equal("style-fashion/beauty", "style-fashion/personal-care", "style-fashion/body-art");
        Resolved.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past);
        Resolved.Topics.Should().Contain(["clothing", "footwear", "fashion-show", "fashion-week", "runway", "textile"])
            .And.NotContain(["jewelry", "cosmetics"]);
    }

    [Fact]
    public void VisaFashionWeek_ShouldMatch()
    {
        var verdict = Judge("afisha", "event", ["style-fashion/high-fashion"], ["runway", "fashion-week"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Clauses.Should().Equal("type:event", "domain:style-fashion", "topic:fashion-week", "topic:runway");
    }

    [Fact]
    public void Texworld_ShouldMatch()
    {
        var verdict = Judge("uzexpocentre", "event", ["business-and-finance/industries/apparel-industry"], ["textile"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Clauses.Should().Equal("type:event", "domain:business-and-finance/industries/apparel-industry", "topic:textile");
        verdict.Context.Should().Contain("defaultKind", "trade-fair").And.Contain("catalog", "ocharo-fashion");
    }

    [Fact]
    public void TftExpo_ShouldMatch()
    {
        var verdict = Judge("anons", "event", ["business-and-finance/industries/apparel-industry", "style-fashion/fashion-trends"], ["fashion-expo", "textile"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Clauses.Should().Equal("type:event", "domain:style-fashion", "domain:business-and-finance/industries/apparel-industry", "topic:textile");
    }

    [Fact]
    public void CaexBuildAndCo_ShouldNotMatch()
    {
        var verdict = Judge("caex", "event", ["business-and-finance/industries/construction-industry"], ["construction"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("no-subject");
    }

    [Fact]
    public void Marathon_ShouldNotMatch()
    {
        var verdict = Judge("afisha", "event", ["healthy-living/fitness-and-exercise/running-and-jogging"], ["marathon"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("no-subject");
    }

    [Fact]
    public void BeautyExpoWithoutClothing_ShouldNotMatch()
    {
        var verdict = Judge("uzexpocentre", "event", ["style-fashion/beauty/makeup-and-accessories"], ["cosmetics"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("except:style-fashion/beauty");
    }

    [Theory]
    [InlineData("style-fashion/personal-care/shaving", "except:style-fashion/personal-care")]
    [InlineData("style-fashion/body-art", "except:style-fashion/body-art")]
    public void PersonalCareAndBodyArtWithoutClothing_ShouldNotMatch(string node, string clause)
    {
        var verdict = Judge("afisha", "event", [node], ["tattoo"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal(clause);
    }

    [Fact]
    public void BeautyExpoWithAFashionShow_ShouldMatch()
    {
        var verdict = Judge("uzexpocentre", "event", ["style-fashion/beauty/makeup-and-accessories"], ["cosmetics", "fashion-show"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Clauses.Should().Equal("type:event", "topic:fashion-show");
    }

    [Fact]
    public void DesignerClothingOnAnArtDomain_ShouldMatch()
    {
        var verdict = Judge("afisha", "event", ["fine-art/design"], ["designer-clothing"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Clauses.Should().Equal("type:event", "topic:clothing");
    }

    [Fact]
    public void FashionListing_ShouldNotMatch()
    {
        var verdict = Judge("afisha", "listing", ["style-fashion/womens-fashion/womens-clothing"], ["clothing"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("no-type:listing");
    }

    [Fact]
    public void UnsureFashionPost_ShouldBePending()
    {
        var verdict = Judge("afisha", null, ["style-fashion/high-fashion"], ["runway"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Pending);
        verdict.Clauses.Should().Equal("unsure-type");
    }

    [Fact]
    public void CraftfairPost_ShouldNotMatch()
    {
        var verdict = Judge("hunarmand", "event", ["style-fashion/high-fashion"], ["runway"]);

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("no-post-source");
    }

    [Fact]
    public void CraftfairPost_ShouldMatchWhenTheSelectorFollowsTheRegistry_WhichBindsEveryProvisionedPublisher()
    {
        var post = Post("hunarmand", PostType.Event, Tags("event", ["style-fashion/high-fashion"], ["runway"], null));

        var verdict = Evaluate(post, Followed);

        verdict.VerdictType.Should().Be(SelectorVerdictType.Match);
        verdict.Context.Should().Contain("postPublisher", "hunarmand").And.Contain("catalog", "ocharo-fashion");
    }

    [Fact]
    public void UntaggedPost_ShouldBePending()
    {
        var verdict = Evaluate(Post("afisha", PostType.Event, []));

        verdict.VerdictType.Should().Be(SelectorVerdictType.Pending);
        verdict.Clauses.Should().Equal("untagged");
    }

    [Fact]
    public void NonEventPost_ShouldNotMatchTheEventSchema()
    {
        var verdict = Evaluate(Post("afisha", PostType.News, Tags("event", ["style-fashion/high-fashion"], ["runway"], null)));

        verdict.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        verdict.Clauses.Should().Equal("no-schema");
    }

    [Fact]
    public void PastEventReport_ShouldNotMatch_WhileOtherTimeframesAndNoTimeframeDo()
    {
        var past = Judge("afisha", "event", ["style-fashion/high-fashion"], ["runway"], "past");
        past.VerdictType.Should().Be(SelectorVerdictType.NoMatch);
        past.Clauses.Should().Equal("exclude-timeframe:past");

        foreach (string timeframe in new[] { "upcoming", "ongoing", "evergreen", "unsure" })
            Judge("afisha", "event", ["style-fashion/high-fashion"], ["runway"], timeframe).VerdictType.Should().Be(SelectorVerdictType.Match, timeframe);
        Judge("afisha", "event", ["style-fashion/high-fashion"], ["runway"], null).VerdictType.Should().Be(SelectorVerdictType.Match, "no timeframe tag: no effect");
    }

    [Fact]
    public void Context_ShouldFollowThePublisherOfTheLink()
    {
        Judge("afisha", "event", ["style-fashion/high-fashion"], []).Context.Should().Equal(new Dictionary<string, string>
            { ["catalog"] = "ocharo-fashion", ["postPublisher"] = "afisha", ["sourceName"] = "Afisha Uzbekistan" }, "Afisha names no defaultKind");
        Judge("caex", "event", ["style-fashion/high-fashion"], []).Context.Should().Equal(new Dictionary<string, string>
            { ["catalog"] = "ocharo-fashion", ["defaultKind"] = "exhibition", ["postPublisher"] = "caex", ["sourceName"] = "CAEx Uzbekistan" });
    }

    private static SelectorEvaluation Judge(string publisher, string? type, string[] domains, string[] topics, string? timeframe = null) =>
        Evaluate(Post(publisher, PostType.Event, Tags(type, domains, topics, timeframe)));

    private static SelectorEvaluation Evaluate(SelectorPostFacts post, SubscriptionSelector? selector = null) =>
        SubscriptionSelectorMatcher.Evaluate(selector ?? Resolved, post,
            new Dictionary<Guid, SelectorSection>(), OcharoSelector.Current.Schema, OcharoSelector.Current.Context);

    /// <summary>The container's publisher for a registry publisher, keyed by its id and named as the registry names it.</summary>
    private static PostPublisherModel GroupOf(string id)
    {
        var publisher = OcharoPostSourceRegistry.Current.PostPublishers.Single(publisher => publisher.Id == id);
        return new PostPublisherModel { Id = Guid.Parse($"00000000-0000-7000-8000-000000000{publisher.Rank:D3}"), Key = id, Name = publisher.Name, Description = "A test publisher.", IsRegistered = true, CreatedAt = DateTimeOffset.UnixEpoch, UpdatedAt = DateTimeOffset.UnixEpoch };
    }

    private static SelectorPostFacts Post(string publisher, PostType kind, IReadOnlyList<PostTag> tags)
    {
        var link = new SelectorLink(Guid.Parse("00000000-0000-7000-8000-000000000201"), Guid.Parse("00000000-0000-7000-8000-000000000301"),
            PostPublishers[publisher].Id, "https://source.example.test/events/1");
        return new SelectorPostFacts
        {
            Envelope = new PostEnvelope
            {
                Type = kind, Title = "A post", Tags = tags,
                Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
            },
            Links = [link], PrimaryLinkId = link.LinkId,
        };
    }

    /// <summary>Adds the model-tier tags the post-tags overlay writes: the type, each domain with every ancestor, the topics and
    /// the timeframe. A node and its ancestors both ride the post, so the selector must read the most specific.</summary>
    private static IReadOnlyList<PostTag> Tags(string? type, string[] domains, string[] topics, string? timeframe)
    {
        var tags = new List<string>();
        if (type is not null)
            tags.Add("type:" + type);
        foreach (string domain in domains)
        {
            var parts = domain.Split('/');
            for (int length = 1; length <= parts.Length; length++)
                tags.Add("domain:" + string.Join('/', parts.Take(length)));
        }
        tags.AddRange(topics.Select(topic => "topic:" + topic));
        if (timeframe is not null)
            tags.Add("timeframe:" + timeframe);

        return [.. tags.Distinct().Select(tag => new PostTag { Tag = tag, TierLevel = ExtractionTierLevel.SmallModel, Version = "post-tags@3" })];
    }
}
