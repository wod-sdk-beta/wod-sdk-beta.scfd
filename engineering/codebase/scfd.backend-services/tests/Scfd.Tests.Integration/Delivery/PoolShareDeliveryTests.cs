using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Catalog;
using Scfd.Tests.Integration.Posts;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>A pool source that is not pool-shareable serves no tenant through delivery: a channel over its pipeline is
/// refused as absent, a channel or a selector over the pool receives none of its posts or links by backfill, ingest or a
/// selector change, and no selector matches through its link. A tenant's own source that is not pool-shareable still
/// serves that tenant.</summary>
[Collection("Post delivery transactions")]
public sealed class PoolShareDeliveryTests
{
    private const string HiddenHost = "hidden.example";

    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];

    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = ["event"], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = ["event"], Domains = [new SelectorDomain { Key = "sports" }] };

    [Fact]
    public async Task Subscribe_ShouldRefuseAChannel_OverAPoolSourceThatIsNotShareable()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var pipeline = await PipelineAsync(host, host.ContainerId, hidden);

        (await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, pipeline)))
            .Should().BeOfType<Result<SubscriptionModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(0, "a refused subscribe writes nothing");
        PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)))
            .PipelineId.Should().Be(host.PipelineId, "a pool-shareable source stays open to every tenant");
    }

    [Fact]
    public async Task Selector_ShouldReceiveNothing_FromAPoolSourceThatIsNotShareable()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var hiddenFirst = await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.");
        var sharedFirst = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.");

        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        var hiddenSecond = await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "lookbook", "The private lookbook for the spring collection is out.");
        var sharedSecond = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "designers", "Young designers present street wear at the city fair.");

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 2);

        page.Data.Select(item => $"{item.PostId}:{item.Reason}").Should().Equal($"{sharedFirst}:backfill", $"{sharedSecond}:ingest");

        var later = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-sports", Sports)));
        var change = PostHost.Value(await host.Delivery.SetSelectorAsync(later.Id, new SelectorChange { Selector = Fashion }));

        change.NewMatches.Should().Be(2, "the change window re-judges the hidden posts too, and writes only the shared ones");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE post_id = ANY(@posts)",
            ("posts", new[] { hiddenFirst, hiddenSecond }))).Should().Be(0, "no tenant's selector holds a post of the hidden source");
    }

    [Fact]
    public async Task Selector_ShouldReceiveAMixedPoolPost_WithOnlyItsShareableLink()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        var post = await SaveMixedAsync(host, hidden);

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        AssertSharedCopy(host, page.Data.Should().ContainSingle().Which, post);
        (await HiddenLinkEventsAsync(host, hidden)).Should().Be(0, "no stored event carries the hidden link");
    }

    [Fact]
    public async Task Channel_ShouldReceiveAMixedPoolPost_WithOnlyItsShareableLink()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var live = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        var post = await SaveMixedAsync(host, hidden);

        AssertSharedCopy(host, (await host.PullUntilAsync(live.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which, post);

        var backfilled = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId) with
        {
            Context = new Dictionary<string, string> { ["catalog"] = "backfill" },
        }));
        var backfill = (await host.PullUntilAsync(backfilled.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which;

        backfill.Reason.Should().Be("backfill");
        AssertSharedCopy(host, backfill, post);
        (await HiddenLinkEventsAsync(host, hidden)).Should().Be(0, "no stored channel event carries the hidden link");
    }

    [Fact]
    public async Task Channel_ShouldReceiveNothing_OnceItsPoolSourceStopsBeingShareable()
    {
        await using var host = await PostHost.StartAsync();
        var channel = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        var first = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.");

        (await host.PullUntilAsync(channel.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(first);

        await host.ScalarAsync<object>("UPDATE scfd.sources SET pool_shareable=false WHERE id=@id", ("id", host.SourceId));
        await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "designers", "Young designers present street wear at the city fair.");
        await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "The open fashion week adds a second runway evening.");

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", channel.Id)))
            .Should().Be(1, "a post whose only link is hidden reaches no channel, neither as new, changed nor unmatched");
    }

    [Fact]
    public async Task Selector_ShouldNotMatchAMixedPoolPost_ThroughItsHiddenLink()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var throughHidden = Fashion with { Sources = new SelectorSources { Include = [new SelectorSourceRef { SourceId = hidden }] } };
        var named = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "hidden-fashion", throughHidden)));
        var open = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        var post = await SaveMixedAsync(host, hidden);

        (await host.PullUntilAsync(open.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(post);
        (await EventsAsync(host, named.Id)).Should().Be(0, "the selector names only the hidden source, and the tenant's copy has no link of it");

        var backfilled = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "later-hidden", throughHidden)));
        (await EventsAsync(host, backfilled.Id)).Should().Be(0, "a backfill judges the tenant's copy too");

        var change = PostHost.Value(await host.Delivery.SetSelectorAsync(open.Id, new SelectorChange { Selector = throughHidden }));
        change.NewMatches.Should().Be(0);
        change.Unmatched.Should().Be(1, "the change window judges the tenant's copy, which the hidden source no longer admits");
    }

    [Fact]
    public async Task Delivery_ShouldNotNameAHiddenTriggerLink_AndSendNoStateChangeOfIt()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var channel = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        var selector = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        const string origin = "https://organizer.example/couture-week";
        var post = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.", origin);
        await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.", origin,
            envelope => envelope with { Author = new PostAuthor { Name = "Closed atelier" } });
        var hiddenLink = PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, post)).Links.Single(link => link.SourceId == hidden).Id;

        foreach (var id in new[] { channel.Id, selector.Id })
            (await EventsAsync(host, id)).Should().Be(2, "the hidden capture's revision still reaches the tenant, trimmed");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE link_id=@link", ("link", hiddenLink)))
            .Should().Be(0, "no tenant event names the hidden link as its trigger");

        PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContainerId, hidden,
            new LinkObservation { ExternalKey = "atelier", Signal = LinkSignal.StrongNegative, Reason = "direct_410", HttpStatus = 410 }));

        (await LinkStateEventsAsync(host)).Should().Be(0, "a hidden link's own state change reaches no tenant");

        PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContainerId, host.SourceId,
            new LinkObservation { ExternalKey = "runway", Signal = LinkSignal.StrongNegative, Reason = "direct_410", HttpStatus = 410 }));

        (await LinkStateEventsAsync(host)).Should().BeGreaterThan(0, "the shared link's state change still does");
    }

    [Fact]
    public async Task Delivery_ShouldDropADuplicateReference_ToAHiddenLink()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var selector = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        const string text = "On March 5 at 16:30 the atelier hosts a couture masterclass on the colours of the spring fashion week.";
        await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "original", text, "https://organizer.example/original");
        var copy = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "copy", text, "https://organizer.example/copy");

        PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, copy)).Links.Single().Duplicate!.ReferenceSourceId
            .Should().Be(hidden, "the shared copy matches the hidden source's reading");

        var delivered = (await host.PullUntilAsync(selector.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which;

        delivered.PostId.Should().Be(copy);
        var link = delivered.Data!.Value.GetProperty("links").EnumerateArray().Should().ContainSingle().Which;
        (!link.TryGetProperty("duplicate", out var duplicate) || duplicate.ValueKind == JsonValueKind.Null)
            .Should().BeTrue("the tenant's copy drops a duplicate reference to a hidden link");
    }

    [Fact]
    public async Task Extracted_ShouldCarryOnlyTheShareableLink_ToAChannelAndASelector()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var channel = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        var selector = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        var post = await SaveMixedAsync(host, hidden);

        await SourceCatalogExtractedAndAdoptTests.ExtractedAsync(host, post, ":x1");

        foreach (var id in new[] { channel.Id, selector.Id })
        {
            var extracted = (await host.PullUntilAsync(id, page => page.Data.Any(item => item.Type == DeliveryEventTypes.PostExtracted))).Data
                .Should().ContainSingle(item => item.Type == DeliveryEventTypes.PostExtracted).Which;
            AssertSharedCopy(host, extracted, post);
        }
        (await HiddenLinkEventsAsync(host, hidden)).Should().Be(0, "no extraction event carries the hidden link");
    }

    [Fact]
    public async Task Adopt_ShouldNotConsider_APostWhoseOnlyLinkIsHidden()
    {
        await using var host = await PostHost.StartAsync();
        await using var scope = SourceCatalogExtractedAndAdoptTests.Open(host);
        var old = PostHost.Value(await scope.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.");
        var into = PostHost.Value(await scope.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "adopting", Fashion) with { Backfill = BackfillMode.None }));

        (await host.PullUntilAsync(old.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle("the channel holds the post");

        await host.ScalarAsync<object>("UPDATE scfd.sources SET pool_shareable=false WHERE id=@id", ("id", host.SourceId));
        var adopted = PostHost.Value(await scope.Operations.AdoptAsync(new SelectorAdoptRequest { IntoSubscriptionId = into.Id, FromSubscriptionIds = [old.Id] }));

        (adopted.Considered, adopted.New, adopted.Unmatched).Should().Be((0, 0, 0), "the tenant's copy of the post is withheld, so adopt does not count it");
        (await EventsAsync(host, into.Id)).Should().Be(0);
    }

    [Fact]
    public async Task Merge_ShouldSendTheLosersMergedEvent_AsAStubWithoutContent()
    {
        await using var host = await PostHost.StartAsync();
        var hidden = await SourceAsync(host, host.ContainerId, HiddenHost, poolShareable: false);
        var channel = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, host.ContainerId, host.PipelineId)));
        var selector = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, host.ContainerId, "pool-fashion", Fashion)));
        var loser = await SaveMixedAsync(host, hidden);
        var survivor = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "designers", "Young designers present street wear at the city fair.");
        var hiddenLink = PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, loser)).Links.Single(link => link.SourceId == hidden).Id;

        PostHost.Value(await host.Posts.MergeAsync(host.ContainerId, survivor, loser));

        var stored = PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, loser));
        stored.Links.Should().BeEmpty("the loser's links moved to the survivor");
        stored.FieldSources.Values.Should().Contain(hiddenLink, "the loser's stored field sources still name the links that moved");
        stored.Base.Author.Should().NotBeNull("the stored loser keeps the hidden source's content, which only an operator reads");
        foreach (var id in new[] { channel.Id, selector.Id })
        {
            var merged = (await host.PullUntilAsync(id, page => page.Data.Any(item => item.Type == DeliveryEventTypes.PostMerged))).Data
                .Should().ContainSingle(item => item.Type == DeliveryEventTypes.PostMerged).Which;
            merged.PostId.Should().Be(loser, "a tenant that held the loser learns it was merged");
            var data = merged.Data!.Value;
            data.GetProperty("id").GetGuid().Should().Be(loser);
            data.GetProperty("mergedInto").GetGuid().Should().Be(survivor, "the stub keeps the merge pointer");
            data.GetProperty("state").GetString().Should().NotBeNullOrEmpty("the stub keeps the lifecycle state");
            Count(data, "links").Should().Be(0, "a link-less copy carries no link");
            Count(data, "fieldSources").Should().Be(0, "a link-less copy keeps no field source, so none names the hidden link");
            var body = data.GetProperty("base");
            foreach (var field in new[] { "title", "text", "author", "postedAt", "language", "location", "engagement", "eventKind", "kind" })
                body.TryGetProperty(field, out _).Should().BeFalse($"the stub carries no {field}");
            foreach (var field in new[] { "media", "links", "prices", "dates", "contacts", "sourceTags", "tags", "extras", "fieldSources", "flags" })
                Count(body, field).Should().Be(0, $"the stub carries no {field}");
        }
        (await host.ScalarAsync<long>("""
            SELECT count(*) FROM scfd.subscription_event e, jsonb_each_text(e.payload->'fieldSources') f WHERE f.value=@link
            """, ("link", hiddenLink.ToString()))).Should().Be(0, "no tenant event names the hidden link in its field sources");
        (await host.ScalarAsync<long>("""
            SELECT count(*) FROM scfd.subscription_event WHERE type='post.merged' AND (payload->'base' ? 'title' OR payload->'base' ? 'text'
                OR payload->'base' ? 'author' OR jsonb_array_length(COALESCE(payload->'base'->'sourceTags','[]')) > 0)
            """)).Should().Be(0, "no tenant's merged event carries the loser's content");
    }

    [Fact]
    public async Task Merge_ShouldSendTheLosersMergedEvent_Whole_InATenantsOwnContainer()
    {
        await using var host = await PostHost.StartAsync();
        var container = PostHost.Value(await host.Registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = host.TenantId })).Id;
        var own = await SourceAsync(host, container, HiddenHost, poolShareable: false);
        var pipeline = await PipelineAsync(host, container, own);
        var channel = PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, container, pipeline)));
        var loser = await SaveAsync(host, container, own, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.");
        var survivor = await SaveAsync(host, container, own, HiddenHost, "designers", "Young designers present street wear at the city fair.");

        PostHost.Value(await host.Posts.MergeAsync(container, survivor, loser));

        var merged = (await host.PullUntilAsync(channel.Id, page => page.Data.Any(item => item.Type == DeliveryEventTypes.PostMerged))).Data
            .Should().ContainSingle(item => item.Type == DeliveryEventTypes.PostMerged).Which;
        merged.PostId.Should().Be(loser);
        merged.Data!.Value.GetProperty("base").GetProperty("text").GetString()
            .Should().Contain("closed atelier", "a tenant's own container is never narrowed, so its loser keeps its content");
    }

    [Fact]
    public async Task Delivery_ShouldServeATenantsOwnSource_ThatIsNotPoolShareable()
    {
        await using var host = await PostHost.StartAsync();
        var container = PostHost.Value(await host.Registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = host.TenantId })).Id;
        var own = await SourceAsync(host, container, HiddenHost, poolShareable: false);
        var pipeline = await PipelineAsync(host, container, own);

        PostHost.Value(await host.Delivery.SubscribeAsync(Channel(host.TenantId, container, pipeline))).PipelineId.Should().Be(pipeline);
        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(Selector(host.TenantId, container, "own-fashion", Fashion)));
        var post = await SaveAsync(host, container, own, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.");

        (await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1)).Data.Should().ContainSingle().Which.PostId.Should().Be(post);
    }

    /// <summary>Saves a capture of the hidden source and then one of the shared source that name the same origin, so the
    /// pool holds one post with both links; the hidden capture alone carries an author and the shared one alone source tags,
    /// so one field source names each link.</summary>
    private static async Task<Guid> SaveMixedAsync(PostHost host, Guid hidden)
    {
        const string origin = "https://organizer.example/couture-week";
        var post = await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.", origin,
            envelope => envelope with { Author = new PostAuthor { Name = "Closed atelier" } });
        var mixed = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.", origin,
            envelope => envelope with { SourceTags = ["runway"] });

        mixed.Should().Be(post, "both captures name the same origin, so the pool holds one post with both links");
        var stored = PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, post));
        stored.Links.Select(link => link.SourceId).Should().BeEquivalentTo(new[] { hidden, host.SourceId });
        stored.FieldSources["author"].Should().Be(stored.Links.Single(link => link.SourceId == hidden).Id);
        stored.FieldSources["sourceTags"].Should().Be(stored.Links.Single(link => link.SourceId == host.SourceId).Id);

        return post;
    }

    /// <summary>Asserts that a delivered event carries the mixed post with only its shared link, the field source that names
    /// that link, and no field source that names the hidden one.</summary>
    private static void AssertSharedCopy(PostHost host, DeliveryEvent delivered, Guid post)
    {
        delivered.PostId.Should().Be(post);
        var links = delivered.Data!.Value.GetProperty("links");
        links.GetArrayLength().Should().Be(1, "the hidden source's link is cut from the tenant's copy");
        links[0].GetProperty("sourceId").GetGuid().Should().Be(host.SourceId);
        var sharedLink = links[0].GetProperty("id").GetGuid();
        var fieldSources = delivered.Data!.Value.GetProperty("fieldSources").EnumerateObject()
            .ToDictionary(field => field.Name, field => field.Value.GetGuid());
        fieldSources.Should().ContainKey("sourceTags").WhoseValue.Should().Be(sharedLink, "the field the shared link supplied keeps its source");
        fieldSources.Should().NotContainKey("author", "the field the hidden link supplied loses its source");
        fieldSources.Values.Should().OnlyContain(link => link == sharedLink, "no field names the hidden link");
    }

    private static Task<long> HiddenLinkEventsAsync(PostHost host, Guid hidden) => host.ScalarAsync<long>("""
        SELECT count(*) FROM scfd.subscription_event e, jsonb_array_elements(e.payload->'links') l WHERE l->>'sourceId'=@hidden
        """, ("hidden", hidden.ToString()));

    private static Task<long> LinkStateEventsAsync(PostHost host) =>
        host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE type=@type", ("type", DeliveryEventTypes.LinkState));

    private static int Count(JsonElement element, string property) =>
        !element.TryGetProperty(property, out var value) ? 0
        : value.ValueKind == JsonValueKind.Array ? value.GetArrayLength()
        : value.ValueKind == JsonValueKind.Object ? value.EnumerateObject().Count()
        : value.ValueKind == JsonValueKind.Null ? 0 : 1;

    private static Task<long> EventsAsync(PostHost host, Guid subscriptionId) =>
        host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@id", ("id", subscriptionId));

    private static async Task<Guid> SourceAsync(PostHost host, Guid containerId, string handle, bool poolShareable) =>
        PostHost.Value(await host.Registry.RegisterSourceAsync(new SourceRegistration
        {
            ContainerId = containerId, Family = SourceFamily.Site, Handle = handle, Coverage = SourceCoverage.Whole,
            Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch, PoolShareable = poolShareable,
        })).Id;

    private static async Task<Guid> PipelineAsync(PostHost host, Guid containerId, Guid sourceId) =>
        PostHost.Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContainerId = containerId, SourceId = sourceId,
            Schedules = [new ScheduleDeclaration { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) }],
        })).Id;

    private static SubscriptionDeclaration Channel(Guid tenantId, Guid containerId, Guid pipelineId) => new()
    {
        TenantId = tenantId, ContainerId = containerId, PipelineId = pipelineId, Context = new Dictionary<string, string> { ["catalog"] = "events" },
    };

    private static SubscriptionDeclaration Selector(Guid tenantId, Guid containerId, string name, SubscriptionSelector selector) => new()
    {
        TenantId = tenantId, ContainerId = containerId, Name = name, Selector = selector,
        Context = new Dictionary<string, string> { ["catalog"] = "fashion" },
    };

    /// <summary>Saves a capture of one source whose envelope carries the fashion tags as its Layer 1 answer; captures that
    /// name the same <paramref name="origin"/> resolve to one post.</summary>
    private static async Task<Guid> SaveAsync(PostHost host, Guid containerId, Guid sourceId, string domain, string key, string text,
        string? origin = null, Func<PostEnvelope, PostEnvelope>? shape = null)
    {
        var envelope = PostStoreTests.Envelope($"Title of {key}", text) with
        {
            Tags = [.. FashionTags.Select(tag => new PostTag { Tag = tag, Tier = ExtractionTier.SmallModel })],
        };

        return PostHost.Value(await host.Posts.SaveCaptureAsync(containerId, sourceId, null, PostStoreTests.Capture(host, key, text, domain) with { OriginKey = origin },
            shape is null ? envelope : shape(envelope))).Post.Id;
    }
}
