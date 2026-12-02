using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Layer 2 extraction demand from active selector subscriptions: the pairs a selector adds to the configured list,
/// each scoped to the container its subscription follows, how long they are cached, and the extractions a created or
/// changed selector queues for its new pairs in its own container.</summary>
[Collection("Post delivery transactions")]
public sealed class SelectorDemandTests
{
    private const string Title = "Tashkent Fashion Week";
    private const string Text = "Moda haftaligi 12-14 dekabr kunlari Uzexpocentre'da bo'ladi.";
    private const string FlatTitle = "2-room flat";
    private const string FlatText = "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga.";
    private const string Work = "SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind";

    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = ["event"], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = ["event"], Domains = [new SelectorDomain { Key = "sports" }] };
    private static readonly SubscriptionSelector Flats = new() { SubjectTypes = ["listing"], Domains = [new SelectorDomain { Key = "real-estate" }] };

    [Fact]
    public async Task Demand_ShouldUniteTheConfigListWithActiveSelectors()
    {
        await using var host = await PostHost.StartAsync();
        await using var demand = Open(host, new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
        (await demand.WantedAsync()).Should().Equal(Pairs("listing:real-estate"), "no selector wants anything yet");

        await SubscribeAsync(host, "beauty-less", new SubscriptionSelector
        {
            SubjectTypes = ["event"], Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] }],
            Topics = ["textile"], ExcludeDomains = ["sports"],
        });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "every-sport", new SubscriptionSelector { Domains = [new SelectorDomain { Key = "sports" }, new SelectorDomain { Key = "real-estate" }] });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "topics-only", new SubscriptionSelector { Topics = ["textile"] });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "again", Fashion);
        demand.Invalidate();

        PostExtractionWant[] expected = [.. Pairs("listing:real-estate"),
            .. In(host.ContainerId, "event:style-fashion", "event:sports", "event:real-estate", "listing:sports")];
        (await demand.WantedAsync()).Should().Equal(expected,
            "the config list first, in every container, then each active selector's domain includes crossed with its types, in its "
            + "container, once each; a selector pair the list names is the list's; except lists, topics and exclusions add nothing");
    }

    [Fact]
    public async Task Demand_ShouldDropAnArchivedSelector_AfterInvalidate()
    {
        await using var host = await PostHost.StartAsync();
        await using var demand = Open(host);
        var subscription = await SubscribeAsync(host, "ocharo-events", Fashion);
        demand.Invalidate();
        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:style-fashion"));

        PostHost.Value(await host.Delivery.SetStateAsync(subscription.Id, SubscriptionState.Suspended));

        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:style-fashion"), "the pairs are cached for ten seconds");
        demand.Invalidate();
        (await demand.WantedAsync()).Should().BeEmpty("a suspended selector wants nothing");

        PostHost.Value(await host.Delivery.SetStateAsync(subscription.Id, SubscriptionState.Active));
        demand.Invalidate();
        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:style-fashion"));

        PostHost.Value(await host.Delivery.SetStateAsync(subscription.Id, SubscriptionState.Archived));
        demand.Invalidate();
        (await demand.WantedAsync()).Should().BeEmpty("an archived selector wants nothing");
    }

    [Fact]
    public async Task Demand_ShouldReadAgain_WhenTheCacheExpires()
    {
        await using var host = await PostHost.StartAsync();
        await using var demand = Open(host);
        (await demand.WantedAsync()).Should().BeEmpty();

        await SubscribeAsync(host, "ocharo-events", Fashion);

        (await demand.WantedAsync()).Should().BeEmpty("the empty answer is still cached");
        host.Clock.Advance(TimeSpan.FromSeconds(9));
        (await demand.WantedAsync()).Should().BeEmpty();
        host.Clock.Advance(TimeSpan.FromSeconds(2));
        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:style-fashion"), "past ten seconds the selectors are read again");
    }

    [Fact]
    public void AddScfdSelectorDemand_ShouldWin_InEitherOrderAgainstAddScfdPostExtraction()
    {
        var before = new ServiceCollection();
        before.AddScfdSelectorDemand();
        before.AddScfdPostExtraction();
        var after = new ServiceCollection();
        after.AddScfdPostExtraction();
        after.AddScfdSelectorDemand();
        after.AddScfdSelectorDemand();

        foreach (var services in new[] { before, after })
        {
            services.Where(descriptor => descriptor.ServiceType == typeof(IPostExtractionDemand)).Should().ContainSingle()
                .Which.ImplementationType.Should().Be(typeof(SelectorPostExtractionDemand));
            services.Where(descriptor => descriptor.ServiceType == typeof(ISelectorChangeHook)).Should().ContainSingle();
        }
    }

    [Fact]
    public async Task SelectorChange_ShouldQueueExtraction_ForItsNewPairs()
    {
        await using var host = await StartExtractingAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(0, "no pair is wanted before a selector names one");

        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, ContainerId = host.ContainerId, Name = "ocharo-events", Selector = Fashion,
        }));

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(1, "the new selector's pair queues the tagged post at once");
        (await WorkAsync(host, saved.Post.Id, "extract-listing")).Should().Be(0);
    }

    [Fact]
    public async Task SelectorChange_ShouldQueueExtraction_WhenASetSelectorAddsAPairTheStoredPostsMatch()
    {
        await using var host = await StartExtractingAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        await host.Tags.ProcessDueAsync();
        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, ContainerId = host.ContainerId, Name = "ocharo-events", Selector = Sports,
        }));

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(0, "a sports selector wants no fashion extraction");

        PostHost.Value(await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorChange { Selector = Fashion }));

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(1);
    }

    [Fact]
    public async Task SelectorPair_ShouldQueueExtraction_OnlyInTheContainerItsSubscriptionFollows()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, ContainerId = a.Container, Name = "a-flats", Selector = Flats,
        }));
        var own = await SaveFlatAsync(host, a);
        var foreign = await SaveFlatAsync(host, b);
        var pool = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;

        await TagFlatsAsync(host, 3);

        (await WorkAsync(host, own, "extract-listing")).Should().Be(1, "tenant A's selector wants its own container's flat");
        (await WorkAsync(host, foreign, "extract-listing")).Should().Be(0, "tenant A's pair buys nothing in tenant B's container");
        (await WorkAsync(host, pool, "extract-listing")).Should().Be(0, "nor in the pool, which A's selector does not follow");

        (await Extraction(host).BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow()
            .Should().Be(1, "the operator's backfill re-arms A's waiting row and matches nothing elsewhere");
        (await WorkAsync(host, foreign, "extract-listing")).Should().Be(0);
        (await WorkAsync(host, pool, "extract-listing")).Should().Be(0);
    }

    [Fact]
    public async Task ConfiguredPair_ShouldStillQueueExtraction_InEveryContainer()
    {
        await using var host = await StartExtractingAsync(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, ContainerId = a.Container, Name = "a-events", Selector = Fashion,
        }));
        var own = await SaveFlatAsync(host, a);
        var foreign = await SaveFlatAsync(host, b);
        var pool = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;

        await TagFlatsAsync(host, 3);

        foreach (var post in new[] { own, foreign, pool })
            (await WorkAsync(host, post, "extract-listing")).Should().Be(1, "the configured list names no container, so it wants the flat everywhere");
    }

    [Fact]
    public async Task SelectorChange_ShouldBackfillOnlyItsOwnContainer()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        var own = await SaveFlatAsync(host, a);
        var foreign = await SaveFlatAsync(host, b);
        var pool = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 3);
        // The configured pair arrives after the tags, so every container's flat is wanted and none is queued yet.
        host.Scoped.GetRequiredService<IOptionsMonitor<PostExtractionOptions>>().CurrentValue.Wanted
            .Add(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });

        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, ContainerId = a.Container, Name = "a-flats", Selector = Flats,
        }));

        (await WorkAsync(host, own, "extract-listing")).Should().Be(1, "A's new selector backfills A's container");
        (await WorkAsync(host, foreign, "extract-listing")).Should().Be(0, "and never tenant B's, though the configured pair wants its flat");
        (await WorkAsync(host, pool, "extract-listing")).Should().Be(0, "nor the pool's");

        (await Extraction(host).BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow().Should().Be(3,
            "the operator's backfill still covers every container: B's and the pool's flats, and A's waiting row re-armed");
        (await WorkAsync(host, foreign, "extract-listing")).Should().Be(1);
        (await WorkAsync(host, pool, "extract-listing")).Should().Be(1);
    }

    [Fact]
    public async Task RemovingASelector_ShouldDropOnlyItsContainersDemand()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        var mine = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, ContainerId = a.Container, Name = "a-flats", Selector = Flats,
        }));
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = b.TenantId, ContainerId = b.Container, Name = "b-flats", Selector = Flats,
        }));
        var demand = (SelectorPostExtractionDemand)host.Scoped.GetRequiredService<IPostExtractionDemand>();
        PostExtractionWant[] both = [.. In(a.Container, "listing:real-estate"), .. In(b.Container, "listing:real-estate")];
        (await demand.WantedAsync()).Should().BeEquivalentTo(both, "each tenant's selector wants the pair in its own container");
        var own = await SaveFlatAsync(host, a);
        await TagFlatsAsync(host, 1);
        (await WorkAsync(host, own, "extract-listing")).Should().Be(1);

        PostHost.Value(await host.Delivery.SetStateAsync(mine.Id, SubscriptionState.Archived));
        host.Clock.Advance(TimeSpan.FromSeconds(11));

        (await demand.WantedAsync()).Should().Equal(In(b.Container, "listing:real-estate"), "only A's container lost its pair");
        var later = await SaveFlatAsync(host, a, "house", "House for sale", "Sotiladi: hovli uy, 6 sotix, Chilonzor tumani.");
        var foreign = await SaveFlatAsync(host, b);
        await TagFlatsAsync(host, 2);
        (await WorkAsync(host, later, "extract-listing")).Should().Be(0, "A's container wants nothing any more");
        (await WorkAsync(host, foreign, "extract-listing")).Should().Be(1, "B's selector still wants its own flat");

        int calls = host.Caller.Requests.Count;
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));
        (await Extraction(host).ProcessDueAsync()).Should().Be(2);

        host.Caller.Requests.Count.Should().Be(calls + 1, "the worker drops A's waiting row unasked and calls the model for B's alone");
        (await WorkAsync(host, own, "extract-listing")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post", ("post", own))).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post", ("post", foreign))).Should().Be(1);
    }

    [Fact]
    public async Task Hook_ShouldStayIdle_WhenTheHostDoesNotExtract()
    {
        await using var host = await PostHost.StartAsync();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddScfdPosts().AddScfdDelivery().AddScfdSelectorDemand();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();

        var subscription = PostHost.Value(await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, ContainerId = host.ContainerId, Name = "ocharo-events", Selector = Fashion,
        }));
        var demand = provider.GetRequiredService<IPostExtractionDemand>();
        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:style-fashion"));

        PostHost.Value(await delivery.SetSelectorAsync(subscription.Id, new SelectorChange { Selector = Sports }));

        (await demand.WantedAsync()).Should().Equal(In(host.ContainerId, "event:sports"),
            "the hook refreshed the cached demand at once, and found no extraction broker to queue with");
    }

    private static async Task<SubscriptionModel> SubscribeAsync(PostHost host, string name, SubscriptionSelector selector) =>
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, ContainerId = host.ContainerId, Name = name, Selector = selector, Backfill = BackfillMode.None,
        }));

    /// <summary>Pairs the configured list names: in every container.</summary>
    private static PostExtractionWant[] Pairs(params string[] pairs) => In(null, pairs);

    /// <summary>Pairs a selector following <paramref name="containerId"/> adds.</summary>
    private static PostExtractionWant[] In(Guid? containerId, params string[] pairs) =>
        [.. pairs.Select(pair => pair.Split(':')).Select(parts => new PostExtractionWant { SubjectType = parts[0], Domain = parts[1], ContainerId = containerId })];

    /// <summary>Registers a tenant with a private container of its own and one source in it.</summary>
    private static async Task<TenantSpace> TenantAsync(TagsHost host, string slug)
    {
        var tenant = PostHost.Value(await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = slug })).Id;
        var container = PostHost.Value(await host.Registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = tenant })).Id;
        var source = PostHost.Value(await host.Registry.RegisterSourceAsync(new SourceRegistration
        {
            ContainerId = container, Family = SourceFamily.Site, Handle = $"{slug}.uz", Coverage = SourceCoverage.Whole,
            Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch, Authority = 50, CheckPolicy = "web-direct",
        })).Id;

        return new TenantSpace(tenant, container, source, $"{slug}.uz");
    }

    /// <summary>Saves a flat in a tenant's container; by default the same flat the pool's copy reads.</summary>
    private static async Task<Guid> SaveFlatAsync(TagsHost host, TenantSpace tenant, string key = "flat", string title = FlatTitle,
        string text = FlatText)
    {
        string url = $"https://{tenant.Domain}/{key}";
        var capture = new Capture
        {
            ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = host.Clock.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes($"{title}\n{text}"), ContentProjection = $"{title}\n{text}", HttpStatus = 200,
            ContentType = "text/html",
        };

        return PostHost.Value(await host.Posts.SaveCaptureAsync(tenant.Container, tenant.Source, null, capture,
            PostStoreTests.Envelope(title, text))).Post.Id;
    }

    /// <summary>Tags the waiting posts as real-estate listings.</summary>
    private static async Task TagFlatsAsync(TagsHost host, int count)
    {
        for (int i = 0; i < count; i++)
            host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(count);
    }

    /// <summary>Opens the selector demand over the host's database with its own cache, beside a module that carries no hook.</summary>
    private static DemandScope Open(PostHost host, params PostExtractionWant[] wanted)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddScfdSelectorDemand();
        services.Configure<PostExtractionOptions>(options => options.Wanted = [.. wanted]);
        return new DemandScope(services.BuildServiceProvider(validateScopes: true));
    }

    private sealed class DemandScope(ServiceProvider provider) : IAsyncDisposable
    {
        private SelectorPostExtractionDemand Demand => (SelectorPostExtractionDemand)provider.GetRequiredService<IPostExtractionDemand>();

        internal ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync() => Demand.WantedAsync();
        internal void Invalidate() => Demand.Invalidate();
        public ValueTask DisposeAsync() => provider.DisposeAsync();
    }

    private sealed record TenantSpace(Guid TenantId, Guid Container, Guid Source, string Domain);

    /// <summary>Starts the tagging host with the extraction pass composed, its demand the selector's beside the configured
    /// pairs given, and the extraction use cases and prompts registered as the extraction tests register them.</summary>
    private static async Task<TagsHost> StartExtractingAsync(params PostExtractionWant[] wanted)
    {
        var host = await TagsHost.StartAsync(configure: services =>
        {
            services.AddScfdPostExtraction().Configure(options => options.Wanted = [.. wanted]);
            services.AddScfdSelectorDemand();
        });
        var prompts = host.Scoped.GetRequiredService<IPromptsBroker>();
        foreach (var useCase in PostExtractionConstants.UseCases)
        {
            (await prompts.PutUseCaseAsync(new UseCaseModel
            {
                Key = useCase, PromptMode = PromptMode.Versioned, OutputSchema = PostExtractionDefinitions.OutputSchema(useCase), KeepOutputs = true,
            })).ValueOrThrow();
            (await prompts.SavePromptAsync(new PromptDraft { UseCase = useCase, SystemTemplate = "Extract.", UserTemplate = "{{title}}\n{{text}}", By = "test" }))
                .ValueOrThrow();
        }

        return host;
    }

    private static IPostExtractionBroker Extraction(TagsHost host) => host.Scoped.GetRequiredService<IPostExtractionBroker>();

    private static Task<long> WorkAsync(TagsHost host, Guid postId, string kind) => host.ScalarAsync<long>(Work, ("post", postId), ("kind", kind));
}
