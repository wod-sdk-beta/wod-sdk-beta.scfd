using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>A pool source that is not pool-shareable serves no tenant through delivery: a channel over its pipeline is
/// refused as absent, and a selector over the pool receives none of its posts by backfill, ingest or a selector change.
/// A tenant's own source that is not pool-shareable still serves that tenant.</summary>
[Collection("Post delivery transactions")]
public sealed class PoolShareDeliveryTests
{
    private const string HiddenHost = "hidden.example";

    private static readonly string[] FashionTags = ["type:event", "domain:style-fashion/high-fashion", "domain:style-fashion", "topic:fashion-week"];

    private static readonly SubscriptionSelector Fashion = new() { EntityTypes = ["event"], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { EntityTypes = ["event"], Domains = [new SelectorDomain { Key = "sports" }] };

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
        const string origin = "https://organizer.example/couture-week";
        var post = await SaveAsync(host, host.ContainerId, hidden, HiddenHost, "atelier", "A closed atelier shows its winter couture line to buyers.", origin);
        var mixed = await SaveAsync(host, host.ContainerId, host.SourceId, "mstar.uz", "runway", "An open fashion week starts its runway programme downtown.", origin);

        mixed.Should().Be(post, "both captures name the same origin, so the pool holds one post with both links");
        PostHost.Value(await host.Posts.GetPostAsync(host.ContainerId, post)).Links.Select(link => link.SourceId)
            .Should().BeEquivalentTo(new[] { hidden, host.SourceId });

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1);

        var delivered = page.Data.Should().ContainSingle().Which;
        delivered.PostId.Should().Be(post);
        var links = delivered.Data!.Value.GetProperty("links");
        links.GetArrayLength().Should().Be(1, "the hidden source's link is cut from the tenant's copy");
        links[0].GetProperty("sourceId").GetGuid().Should().Be(host.SourceId);
        var sharedLink = links[0].GetProperty("id").GetGuid();
        delivered.Data!.Value.GetProperty("fieldSources").EnumerateObject().Select(field => field.Value.GetGuid()).Except([sharedLink])
            .Should().BeEmpty("no field names the hidden link");
        (await host.ScalarAsync<long>("""
            SELECT count(*) FROM scfd.subscription_event e, jsonb_array_elements(e.payload->'links') l WHERE l->>'sourceId'=@hidden
            """, ("hidden", hidden.ToString()))).Should().Be(0, "no stored event carries the hidden link");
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
        string? origin = null) =>
        PostHost.Value(await host.Posts.SaveCaptureAsync(containerId, sourceId, null, PostStoreTests.Capture(host, key, text, domain) with { OriginKey = origin },
            PostStoreTests.Envelope($"Title of {key}", text) with
            {
                Tags = [.. FashionTags.Select(tag => new PostTag { Tag = tag, Tier = ExtractionTier.SmallModel })],
            })).Post.Id;
}
