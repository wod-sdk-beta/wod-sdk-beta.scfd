using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace Scfd.Tests.Unit.Delivery;

public sealed class SelectorRulesTests
{
    private static readonly Guid ContentPublisherId = Guid.Parse("0f000000-0000-0000-0000-000000000001");
    private static readonly Guid ContentSourceId = Guid.Parse("0f000000-0000-0000-0000-000000000002");

    public static TheoryData<string, SubscriptionSelector, string> Refusals => new()
    {
        { "unknown subject type", new() { SubjectTypes = [(SubjectType)99] }, "Subject type" },
        { "domain key with a space", new() { Domains = [new() { Key = "style fashion" }] }, "taxonomy key" },
        { "domain key with a trailing slash", new() { Domains = [new() { Key = "style-fashion/" }] }, "taxonomy key" },
        { "empty domain key", new() { Domains = [new() { Key = "" }] }, "taxonomy key" },
        { "bad excluded domain key", new() { ExcludeDomains = ["sports//running"] }, "Excluded domain key" },
        { "except equal to its key", new() { Domains = [new() { Key = "style-fashion", Except = ["style-fashion"] }] }, "strictly under" },
        { "except beside its key", new() { Domains = [new() { Key = "style-fashion", Except = ["style-fashionable/beauty"] }] }, "strictly under" },
        { "except of another domain", new() { Domains = [new() { Key = "style-fashion", Except = ["sports/running"] }] }, "strictly under" },
        { "except above its key", new() { Domains = [new() { Key = "style-fashion/beauty", Except = ["style-fashion"] }] }, "strictly under" },
        { "bad except key", new() { Domains = [new() { Key = "style-fashion", Except = ["style-fashion/beauty_care"] }] }, "taxonomy key" },
        { "topic with a space", new() { Topics = ["fashion show"] }, "Topic" },
        { "topic with a leading hyphen", new() { Topics = ["-runway"] }, "Topic" },
        { "topic over 40 characters", new() { Topics = [new string('a', 41)] }, "Topic" },
        { "bad excluded topic", new() { ExcludeTopics = ["city/marathon"] }, "Topic" },
        { "unknown timeframe", new() { ExcludeTimeframes = [(PostTimeframeType)99] }, "Timeframe" },
        { "ref without an id", new() { ContentSources = new() { Include = [new()] } }, "exactly one" },
        { "ref with two ids", new() { ContentSources = new() { Include = [new() { ContentPublisherId = ContentPublisherId, ContentSourceId = ContentSourceId }] } }, "exactly one" },
        { "ref with three ids", new() { ContentSources = new() { Exclude = [new() { ContentPublisherId = ContentPublisherId, ContentSourceId = ContentSourceId, PipelineId = Guid.NewGuid() }] } }, "exactly one" },
        { "exclude ref with context", new() { ContentSources = new() { Exclude = [new() { ContentSourceId = ContentSourceId, Context = Pairs(1) }] } }, "excluded source ref" },
        { "domains over the limit", new() { Domains = Enumerable.Range(0, SelectorRules.MaxDomains + 1).Select(index => new SelectorDomain { Key = "domain-" + index }).ToArray() }, "at most 50 domains" },
        { "exceptions over the limit", new() { Domains = [new() { Key = "style-fashion", Except = Enumerable.Range(0, SelectorRules.MaxExcept + 1).Select(index => "style-fashion/node-" + index).ToArray() }] }, "at most 20 exceptions" },
        { "topics over the limit", new() { Topics = Enumerable.Range(0, SelectorRules.MaxTopics + 1).Select(index => "topic-" + index).ToArray() }, "at most 100 topics" },
        { "excluded topics over the limit", new() { ExcludeTopics = Enumerable.Range(0, SelectorRules.MaxTopics + 1).Select(index => "topic-" + index).ToArray() }, "excludes at most 100 topics" },
        { "excluded domains over the limit", new() { ExcludeDomains = Enumerable.Range(0, SelectorRules.MaxExcludeDomains + 1).Select(index => "domain-" + index).ToArray() }, "excludes at most 50 domains" },
        { "excluded timeframes over the limit", new() { ExcludeTimeframes = [PostTimeframeType.Upcoming, PostTimeframeType.Ongoing, PostTimeframeType.Past, PostTimeframeType.Evergreen, PostTimeframeType.Unsure, (PostTimeframeType)99] }, "excludes at most 5 timeframes" },
        { "includes over the limit", new() { ContentSources = new() { Include = Refs(SelectorRules.MaxRefs + 1) } }, "include list" },
        { "excludes over the limit", new() { ContentSources = new() { Exclude = Refs(SelectorRules.MaxRefs + 1) } }, "exclude list" },
        { "context pairs over the limit", new() { ContentSources = new() { Include = [new() { ContentSourceId = ContentSourceId, Context = Pairs(SelectorRules.MaxRefContext + 1) }] } }, "at most 32 pairs" },
        { "context key over the limit", new() { ContentSources = new() { Include = [new() { ContentSourceId = ContentSourceId, Context = new Dictionary<string, string> { [new string('k', 65)] = "v" } }] } }, "Context key" },
        { "empty context key", new() { ContentSources = new() { Include = [new() { ContentSourceId = ContentSourceId, Context = new Dictionary<string, string> { [" "] = "v" } }] } }, "Context key" },
        { "context value over the limit", new() { ContentSources = new() { Include = [new() { ContentSourceId = ContentSourceId, Context = new Dictionary<string, string> { ["k"] = new string('v', 513) } }] } }, "at most 512" },
    };

    public static TheoryData<string, SubscriptionSelector> WrittenLoosely => new()
    {
        { "uppercase domain key", new() { Domains = [new() { Key = " Style-Fashion " }] } },
        { "uppercase except key", new() { Domains = [new() { Key = "style-fashion", Except = ["style-fashion/Beauty"] }] } },
        { "uppercase topic", new() { Topics = ["Fashion-Show"] } },
        { "repeats past the limit", new() { Topics = Enumerable.Repeat("runway", SelectorRules.MaxTopics + 1).ToArray() } },
        { "a repeated timeframe", new() { ExcludeTimeframes = [.. Enum.GetValues<PostTimeframeType>(), PostTimeframeType.Upcoming] } },
        { "a null domain", new() { Domains = [null!] } },
        { "a repeated domain whose exceptions are dropped", new() { Domains = [new() { Key = "style-fashion" }, new() { Key = "Style-Fashion", Except = ["sports"] }] } },
    };

    [Theory]
    [MemberData(nameof(WrittenLoosely))]
    public void Validate_ShouldAccept_WhatTheStoredFormDrops(string reason, SubscriptionSelector selector)
    {
        Validate(selector).Should().BeNull(reason);
        Validate(SelectorRules.Normalize(selector)).Should().BeNull(reason);
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public void Validate_ShouldRefuse(string reason, SubscriptionSelector selector, string expected)
    {
        var problem = Validate(selector);

        problem.Should().NotBeNull(reason);
        problem.Should().Contain(expected, because: reason);
    }

    [Fact]
    public void Validate_ShouldAccept_AnEmptySelector_AndOneAtEveryLimit()
    {
        Validate(new SubscriptionSelector()).Should().BeNull();

        var atTheLimits = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event, SubjectType.Listing],
            Domains = Enumerable.Range(0, SelectorRules.MaxDomains).Select(index => new SelectorDomain
            {
                Key = "domain-" + index, Except = Enumerable.Range(0, SelectorRules.MaxExcept).Select(node => $"domain-{index}/node-{node}").ToArray(),
            }).ToArray(),
            Topics = Enumerable.Range(0, SelectorRules.MaxTopics).Select(index => "topic-" + index).ToArray(),
            ExcludeDomains = Enumerable.Range(0, SelectorRules.MaxExcludeDomains).Select(index => "excluded/domain-" + index).ToArray(),
            ExcludeTopics = [new string('a', SelectorRules.MaxTopicLength)],
            ExcludeTimeframes = [.. Enum.GetValues<PostTimeframeType>()],
            ContentSources = new SelectorContentSources
            {
                Include = [.. Refs(SelectorRules.MaxRefs - 1), new() { ContentSourceId = ContentSourceId, Context = Pairs(SelectorRules.MaxRefContext) }],
                Exclude = Refs(SelectorRules.MaxRefs),
            },
        };

        Validate(atTheLimits).Should().BeNull();
    }

    [Theory]
    [InlineData(PostTimeframeType.Upcoming)]
    [InlineData(PostTimeframeType.Ongoing)]
    [InlineData(PostTimeframeType.Past)]
    [InlineData(PostTimeframeType.Evergreen)]
    [InlineData(PostTimeframeType.Unsure)]
    public void Validate_ShouldAcceptEachTimeframe(PostTimeframeType timeframe)
    {
        Validate(new SubscriptionSelector { ExcludeTimeframes = [timeframe] }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptOcharosSelector()
    {
        var selector = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event],
            Domains =
            [
                new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty", "style-fashion/personal-care", "style-fashion/body-art"] },
                new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" },
            ],
            Topics = ["textile", "textiles", "ikat", "fashion-show", "fashion-week", "runway"],
            ExcludeTimeframes = [PostTimeframeType.Past],
            ContentSources = new SelectorContentSources { Include = [new() { ContentPublisherId = ContentPublisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "trade-fair" } }] },
        };

        Validate(selector).Should().BeNull();
    }

    [Fact]
    public void Normalize_ShouldTrimLowercaseAndDedupe()
    {
        var raw = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event, SubjectType.Event, SubjectType.Listing],
            Domains =
            [
                new SelectorDomain { Key = " Style-Fashion ", Except = [" Style-Fashion/Beauty", "style-fashion/beauty", "style-fashion/body-art"] },
                new SelectorDomain { Key = "style-fashion", Except = [] },
                new SelectorDomain { Key = "BUSINESS-and-finance/industries/apparel-industry" },
            ],
            Topics = [" Textile ", "textile", "Runway", "ikat"],
            ExcludeDomains = [" Sports ", "sports"],
            ExcludeTopics = ["Marathon", " marathon"],
            ExcludeTimeframes = [PostTimeframeType.Past, PostTimeframeType.Past, PostTimeframeType.Upcoming, PostTimeframeType.Past],
            ContentSources = new SelectorContentSources
            {
                Include =
                [
                    new() { ContentPublisherId = ContentPublisherId, Context = Pairs(2) },
                    new() { ContentPublisherId = ContentPublisherId, Context = Pairs(2) },
                    new() { ContentPublisherId = ContentPublisherId, Context = Pairs(3) },
                ],
                Exclude = [new() { ContentSourceId = ContentSourceId }, new() { ContentSourceId = ContentSourceId }],
            },
        };

        Validate(raw).Should().BeNull("the rules judge the stored form");
        var normalized = SelectorRules.Normalize(raw);

        normalized.SubjectTypes.Should().Equal(SubjectType.Event, SubjectType.Listing);
        normalized.Domains.Select(domain => domain.Key).Should().Equal("style-fashion", "business-and-finance/industries/apparel-industry");
        normalized.Domains[0].Except.Should().Equal("style-fashion/beauty", "style-fashion/body-art");
        normalized.Topics.Should().Equal("textile", "runway", "ikat");
        normalized.ExcludeDomains.Should().Equal("sports");
        normalized.ExcludeTopics.Should().Equal("marathon");
        normalized.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past, PostTimeframeType.Upcoming);
        normalized.ContentSources.Include.Should().HaveCount(2);
        normalized.ContentSources.Include[0].Context.Should().BeEquivalentTo(Pairs(2));
        normalized.ContentSources.Include[1].Context.Should().BeEquivalentTo(Pairs(3));
        normalized.ContentSources.Exclude.Should().ContainSingle();
        Validate(normalized).Should().BeNull();
        SelectorRules.Normalize(normalized).Should().BeEquivalentTo(normalized);
    }

    [Fact]
    public void Normalize_ShouldKeepContextAsGiven_AndReplaceNullsWithEmptyLists()
    {
        var raw = JsonSerializer.Deserialize<SubscriptionSelector>("""
            { "topics": null, "excludeTimeframes": null, "domains": [null], "contentSources": { "include": [ { "contentSourceId": "0f000000-0000-0000-0000-000000000002", "context": { "defaultKind": "Trade-Fair" } }, null ], "exclude": null } }
            """, JsonOptionsConstants.Default)!;

        var normalized = SelectorRules.Normalize(raw);

        normalized.Topics.Should().BeEmpty();
        normalized.ExcludeTimeframes.Should().BeEmpty();
        normalized.Domains.Should().BeEmpty();
        normalized.ContentSources.Include.Should().ContainSingle().Which.Context["defaultKind"].Should().Be("Trade-Fair");
        normalized.ContentSources.Exclude.Should().BeEmpty();
        Validate(normalized).Should().BeNull();
    }

    [Fact]
    public void Pairs_ShouldCrossTypesWithDomainKeys()
    {
        var domains = new[] { new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] }, new SelectorDomain { Key = "sports" } };

        SelectorRules.Pairs(new SubscriptionSelector { Domains = domains }).Should().Equal(
            ("event", "style-fashion"), ("event", "sports"), ("listing", "style-fashion"), ("listing", "sports"));
        SelectorRules.Pairs(new SubscriptionSelector { SubjectTypes = [SubjectType.Listing], Domains = domains }).Should().Equal(("listing", "style-fashion"), ("listing", "sports"));
        SelectorRules.Pairs(new SubscriptionSelector { SubjectTypes = [SubjectType.Event], Topics = ["textile"], ExcludeDomains = ["sports"], ExcludeTopics = ["marathon"], ExcludeTimeframes = [PostTimeframeType.Past] })
            .Should().BeEmpty();
    }

    [Fact]
    public void MostSpecific_ShouldDropAncestors()
    {
        SelectorRules.MostSpecific(["style-fashion", "style-fashion/beauty", "style-fashion/beauty/makeup", "sports", "sports/running", "sports", "style", "style-fashion/womens-fashion"])
            .Should().Equal("style-fashion/beauty/makeup", "sports/running", "style", "style-fashion/womens-fashion");
        SelectorRules.MostSpecific([]).Should().BeEmpty();
    }

    [Theory]
    [InlineData("style-fashion", "style-fashion", true)]
    [InlineData("style-fashion/beauty", "style-fashion", true)]
    [InlineData("style-fashion/beauty/makeup", "style-fashion/beauty", true)]
    [InlineData("style-fashionable", "style-fashion", false)]
    [InlineData("style", "style-fashion", false)]
    [InlineData("style-fashion", "style-fashion/beauty", false)]
    public void AtOrUnder_ShouldRespectPathBoundaries(string node, string key, bool expected)
    {
        SelectorRules.IsAtOrUnder(node, key).Should().Be(expected);
    }

    [Theory]
    [InlineData("ocharo-events", true)]
    [InlineData("a", true)]
    [InlineData("0-a", true)]
    [InlineData("", false)]
    [InlineData("-events", false)]
    [InlineData("Ocharo", false)]
    [InlineData("ocharo events", false)]
    [InlineData("ocharo-events\n", false)]
    [InlineData(null, false)]
    public void IsName_ShouldAcceptLowercaseSlugs(string? name, bool expected)
    {
        SelectorRules.IsName(name).Should().Be(expected);
    }

    [Fact]
    public void IsName_ShouldLimitTheLengthTo64()
    {
        SelectorRules.IsName(new string('a', 64)).Should().BeTrue();
        SelectorRules.IsName(new string('a', 65)).Should().BeFalse();
    }

    [Fact]
    public void HasTagClause_ShouldBeTrue_ForEachTagFieldAndFalseForContentSourcesAlone()
    {
        SelectorRules.HasTagClause(new SubscriptionSelector()).Should().BeFalse();
        SelectorRules.HasTagClause(new SubscriptionSelector { ContentSources = new SelectorContentSources { Include = [new() { ContentPublisherId = ContentPublisherId }] } }).Should().BeFalse();
        SelectorRules.HasTagClause(new SubscriptionSelector { SubjectTypes = [SubjectType.Event] }).Should().BeTrue();
        SelectorRules.HasTagClause(new SubscriptionSelector { Domains = [new() { Key = "sports" }] }).Should().BeTrue();
        SelectorRules.HasTagClause(new SubscriptionSelector { Topics = ["runway"] }).Should().BeTrue();
        SelectorRules.HasTagClause(new SubscriptionSelector { ExcludeDomains = ["sports"] }).Should().BeTrue();
        SelectorRules.HasTagClause(new SubscriptionSelector { ExcludeTopics = ["marathon"] }).Should().BeTrue();
        SelectorRules.HasTagClause(new SubscriptionSelector { ExcludeTimeframes = [PostTimeframeType.Past] }).Should().BeTrue();
    }

    [Fact]
    public void Selector_ShouldRoundTripOnTheWire()
    {
        var selector = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event],
            Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] }, new SelectorDomain { Key = "business-and-finance/industries/apparel-industry" }],
            Topics = ["textile", "ikat"],
            ExcludeDomains = ["sports"],
            ExcludeTopics = ["marathon"],
            ExcludeTimeframes = [PostTimeframeType.Past, PostTimeframeType.Evergreen],
            ContentSources = new SelectorContentSources
            {
                Include = [new() { ContentPublisherId = ContentPublisherId, Context = new Dictionary<string, string> { ["defaultKind"] = "trade-fair" } }],
                Exclude = [new() { ContentSourceId = ContentSourceId }],
            },
        };

        string json = JsonSerializer.Serialize(selector, JsonOptionsConstants.Default);
        var wire = JsonNode.Parse(json)!.AsObject();

        wire["excludeTimeframes"]!.AsArray().Select(node => node!.GetValue<string>()).Should().Equal("past", "evergreen");
        wire["subjectTypes"]!.AsArray().Should().ContainSingle();
        wire["domains"]![0]!["except"]![0]!.GetValue<string>().Should().Be("style-fashion/beauty");
        wire["contentSources"]!["include"]![0]!["contentPublisherId"]!.GetValue<string>().Should().Be(ContentPublisherId.ToString());
        wire["contentSources"]!["include"]![0]!["context"]!["defaultKind"]!.GetValue<string>().Should().Be("trade-fair");
        wire["contentSources"]!["include"]![0]!.AsObject().ContainsKey("contentSourceId").Should().BeFalse("nulls are omitted");
        var back = JsonSerializer.Deserialize<SubscriptionSelector>(json, JsonOptionsConstants.Default)!;
        back.Should().BeEquivalentTo(selector);
        back.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past, PostTimeframeType.Evergreen);
        Validate(back).Should().BeNull();
    }

    [Fact]
    public void Selector_ShouldReadTheDocumentedWire_AndDefaultEveryMissingField()
    {
        var selector = JsonSerializer.Deserialize<SubscriptionSelector>("""
            {
              "subjectTypes": ["event"],
              "domains": [ { "key": "style-fashion", "except": ["style-fashion/beauty"] } ],
              "topics": ["textile"],
              "excludeDomains": [],
              "excludeTopics": [],
              "excludeTimeframes": ["past"],
              "contentSources": { "include": [ { "contentPublisherId": "0f000000-0000-0000-0000-000000000001", "context": { "defaultKind": "trade-fair" } } ], "exclude": [ { "contentSourceId": "0f000000-0000-0000-0000-000000000002" } ] }
            }
            """, JsonOptionsConstants.Default)!;

        selector.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past);
        selector.Domains.Should().ContainSingle().Which.Except.Should().Equal("style-fashion/beauty");
        selector.ContentSources.Include[0].ContentPublisherId.Should().Be(ContentPublisherId);
        selector.ContentSources.Exclude[0].ContentSourceId.Should().Be(ContentSourceId);
        Validate(selector).Should().BeNull();

        var empty = JsonSerializer.Deserialize<SubscriptionSelector>("{}", JsonOptionsConstants.Default)!;
        empty.ExcludeTimeframes.Should().BeEmpty();
        empty.ContentSources.Include.Should().BeEmpty();
        SelectorRules.HasTagClause(empty).Should().BeFalse();
    }

    [Theory]
    [InlineData("""{ "excludeTimeframes": [" Past "] }""")]
    [InlineData("""{ "excludeTimeframes": ["PAST"] }""")]
    public void Selector_ShouldReadAName_InAnyCaseAndSpacing(string json)
    {
        JsonSerializer.Deserialize<SubscriptionSelector>(json, JsonOptionsConstants.Default)!.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past);
    }

    [Theory]
    [InlineData("""{ "subjectTypes": ["movie"] }""")]
    [InlineData("""{ "subjectTypes": [""] }""")]
    [InlineData("""{ "subjectTypes": [1] }""")]
    [InlineData("""{ "subjectTypes": [null] }""")]
    [InlineData("""{ "subjectTypes": "event" }""")]
    [InlineData("""{ "excludeTimeframes": ["1"] }""")]
    [InlineData("""{ "excludeTimeframes": ["past,upcoming"] }""")]
    [InlineData("""{ "excludeTimeframes": ["ongoing, past"] }""")]
    public void Selector_ShouldRefuseWhatNamesNoSingleValue(string json)
    {
        var read = () => JsonSerializer.Deserialize<SubscriptionSelector>(json, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void Contract_ShouldRoundTripTheTypesAroundTheSelector()
    {
        var selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event], ExcludeTimeframes = [PostTimeframeType.Past] };
        var declaration = new SubscriptionDeclaration
        {
            TenantId = Guid.NewGuid(), Name = "ocharo-events", Selector = selector, Schema = "wod.event.v1",
        };
        var match = new SubscriptionMatch { SelectorVersion = 2, VerdictType = SelectorVerdictType.NoMatch, Clauses = ["exclude-timeframe:past"] };
        var update = new SelectorUpdate { Selector = selector, WindowSinceUtc = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), UpdatedBy = "operator" };

        var declarationJson = JsonSerializer.Serialize(declaration, JsonOptionsConstants.Default);
        var matchJson = JsonSerializer.Serialize(match, JsonOptionsConstants.Default);

        JsonNode.Parse(declarationJson)!.AsObject().ContainsKey("pipelineId").Should().BeFalse("a selector declaration carries no pipeline");
        JsonNode.Parse(declarationJson)!["selector"]!["excludeTimeframes"]![0]!.GetValue<string>().Should().Be("past");
        JsonNode.Parse(matchJson)!["verdictType"]!.GetValue<string>().Should().Be("noMatch");
        JsonSerializer.Deserialize<SubscriptionDeclaration>(declarationJson, JsonOptionsConstants.Default).Should().BeEquivalentTo(declaration);
        JsonSerializer.Deserialize<SubscriptionMatch>(matchJson, JsonOptionsConstants.Default).Should().BeEquivalentTo(match);
        JsonSerializer.Deserialize<SelectorUpdate>(JsonSerializer.Serialize(update, JsonOptionsConstants.Default), JsonOptionsConstants.Default).Should().BeEquivalentTo(update);
    }

    private static Dictionary<string, string> Pairs(int count) =>
        Enumerable.Range(0, count).ToDictionary(index => "key" + index, index => "value" + index);

    private static SelectorContentSourceRef[] Refs(int count) =>
        Enumerable.Range(0, count).Select(_ => new SelectorContentSourceRef { ContentSourceId = Guid.NewGuid() }).ToArray();

    private static string? Validate(SubscriptionSelector selector) => SelectorValidation.Check(selector)?.Message;
}
