using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Layer 2 extraction demand from active selector subscriptions: added pairs, cache, queued work.</summary>
[Collection("Post delivery transactions")]
public sealed class SelectorDemandTests
{
    private const string Title = "Tashkent Fashion Week";
    private const string Text = "Moda haftaligi 12-14 dekabr kunlari Uzexpocentre'da bo'ladi.";
    private const string FlatTitle = "2-room flat";
    private const string FlatText = "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga.";
    private const string Work = "SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind";

    private static readonly SubscriptionSelector Fashion = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }] };
    private static readonly SubscriptionSelector Sports = new() { SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "sports" }] };
    private static readonly SubscriptionSelector Flats = new() { SubjectTypes = [SubjectType.Listing], Domains = [new SelectorDomain { Key = "real-estate" }] };

    [Fact]
    public async Task Demand_ShouldUniteTheConfigListWithActiveSelectors()
    {
        await using var host = await PostHost.StartAsync();
        await using var demand = Open(host, new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
        (await demand.WantedAsync()).Should().Equal(In("listing:real-estate"), "no selector wants anything yet");

        await SubscribeAsync(host, "beauty-less", new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/beauty"] }],
            Topics = ["textile"], ExcludeDomains = ["sports"],
        });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "every-sport", new SubscriptionSelector { Domains = [new SelectorDomain { Key = "sports" }, new SelectorDomain { Key = "real-estate" }] });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "topics-only", new SubscriptionSelector { Topics = ["textile"] });
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await SubscribeAsync(host, "again", Fashion);
        demand.Invalidate();

        PostExtractionWant[] expected = [.. In("listing:real-estate"),
            .. In("event:style-fashion", "event:sports", "event:real-estate", "listing:sports")];
        (await demand.WantedAsync()).Should().Equal(expected,
            "the config list first, then each active selector's domain includes crossed with its types, once each; a selector pair "
            + "the list names is the list's; except lists, topics and exclusions add nothing");
    }

    [Fact]
    public async Task Demand_ShouldDropAnArchivedSelector_AfterInvalidate()
    {
        await using var host = await PostHost.StartAsync();
        await using var demand = Open(host);
        var subscription = await SubscribeAsync(host, "ocharo-events", Fashion);
        demand.Invalidate();
        (await demand.WantedAsync()).Should().Equal(In("event:style-fashion"));

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow();

        (await demand.WantedAsync()).Should().Equal(In("event:style-fashion"), "the pairs are cached for ten seconds");
        demand.Invalidate();
        (await demand.WantedAsync()).Should().BeEmpty("a suspended selector wants nothing");

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).ValueOrThrow();
        demand.Invalidate();
        (await demand.WantedAsync()).Should().Equal(In("event:style-fashion"));

        (await host.Delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Archived)).ValueOrThrow();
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
        (await demand.WantedAsync()).Should().Equal(In("event:style-fashion"), "past ten seconds the selectors are read again");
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
            services.Where(descriptor => descriptor.ServiceType == typeof(ISelectorUpdateHook)).Should().ContainSingle();
        }
    }

    [Fact]
    public async Task SelectorUpdate_ShouldQueueExtraction_ForItsNewPairs()
    {
        await using var host = await StartExtractingAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(0, "no pair is wanted before a selector names one");

        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "ocharo-events", Selector = Fashion,
        })).ValueOrThrow();

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(1, "the new selector's pair queues the tagged post at once");
        (await WorkAsync(host, saved.Post.Id, "extract-listing")).Should().Be(0);
    }

    [Fact]
    public async Task SelectorUpdate_ShouldQueueExtraction_WhenASetSelectorAddsAPairTheStoredPostsMatch()
    {
        await using var host = await StartExtractingAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        await host.Tags.ProcessDueAsync();
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "ocharo-events", Selector = Sports,
        })).ValueOrThrow();

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(0, "a sports selector wants no fashion extraction");

        (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion })).ValueOrThrow();

        (await WorkAsync(host, saved.Post.Id, "extract-event")).Should().Be(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectorUpdate_ShouldKeepItsExtractions_WhenTheHostStopsRightAfterTheCommit(bool isUpdated)
    {
        var stop = new StopAfterCommit();
        await using var host = await StartExtractingAsync(services => services.AddSingleton<ISelectorUpdateHook>(stop));
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 1);
        var declaration = new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = isUpdated ? Sports : Flats };
        var subscription = isUpdated ? (await host.Delivery.SubscribeAsync(declaration)).ValueOrThrow() : null;
        // The host's worker read the pairs just before the change, so it still holds the older ones.
        (await host.Scoped.GetRequiredService<IPostExtractionDemand>().WantedAsync()).Should().NotContain(In("listing:real-estate"));

        stop.Broker = Extraction(host);
        if (subscription is null) (await host.Delivery.SubscribeAsync(declaration, stop.Token)).ValueOrThrow();
        else (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Flats }, stop.Token)).ValueOrThrow();

        stop.Token.IsCancellationRequested.Should().BeTrue("the host stopped between the commit and the extraction hook");
        (await WorkAsync(host, flat, "extract-listing")).Should().Be(1, "the change stored its extractions with itself");
        host.Clock.Advance(TimeSpan.FromSeconds(21));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(ModelAnswers.Listing()));
        (await Extraction(host).ProcessDueAsync()).Should().Be(1, "the next pass finds them");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_extractions WHERE post_id=@post", ("post", flat))).Should().Be("done");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SelectorUpdate_ShouldQueueWhatIsWantedAtItsCommit_WhenPostsMoveAfterItReadThem(bool isUpdated)
    {
        var stop = new StopAfterCommit();
        await using var host = await StartExtractingAsync(services => services.AddSingleton<ISelectorUpdateHook>(stop));
        var declaration = new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = isUpdated ? Sports : Flats };
        var subscription = isUpdated ? (await host.Delivery.SubscribeAsync(declaration)).ValueOrThrow() : null;
        async Task<Guid> OldFlatAsync(string key)
        {
            var id = (await host.SaveAsync(key, $"{FlatTitle} {key}", FlatText)).Post.Id;
            await TagFlatsAsync(host, 1);

            return id;
        }

        Guid kept = await OldFlatAsync("kept"), merged = await OldFlatAsync("merged"), late = await OldFlatAsync("late");
        await host.ScalarAsync<string>("UPDATE scfd.post_tags SET status='failed' WHERE post_id=@post RETURNING status", ("post", late));
        // All of them moved long before the change; only what the case writes below moves after its first read.
        host.Clock.Advance(TimeSpan.FromHours(1));
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var write = await writer.BeginTransactionAsync();
        async Task WriteAsync(string sql, Guid post)
        {
            await using var command = new NpgsqlCommand(sql, writer, write);
            command.Parameters.AddWithValue("post", post);
            command.Parameters.AddWithValue("now", host.Clock.GetUtcNow());
            await command.ExecuteNonQueryAsync();
        }

        await WriteAsync("SELECT pg_advisory_xact_lock(hashtextextended('posts',0)),@post,@now", kept);
        stop.Broker = Extraction(host);
        Task changing = subscription is null ? host.Delivery.SubscribeAsync(declaration, stop.Token)
            : host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Flats }, stop.Token);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        // Another writer finishes while the change waits for the lock: one post gets its tags, another is merged away.
        await WriteAsync("UPDATE scfd.post_tags SET status='done',created_at=@now WHERE post_id=@post", late);
        await WriteAsync("UPDATE scfd.posts SET merged_into=(SELECT id FROM scfd.posts WHERE id<>@post LIMIT 1),last_updated_at=@now WHERE id=@post", merged);
        await write.CommitAsync();
        await changing.WaitAsync(TimeSpan.FromSeconds(30));

        stop.Token.IsCancellationRequested.Should().BeTrue("the host stopped before the hook that looks once more");
        (await WorkAsync(host, kept, "extract-listing")).Should().Be(1);
        (await WorkAsync(host, late, "extract-listing")).Should().Be(1, "its tags came before the change, which no later write looks at again");
        (await WorkAsync(host, merged, "extract-listing")).Should().Be(0);
    }

    [Fact]
    public async Task SelectorUpdate_ShouldQueueForAPairAnotherChangeBrings_WhileItWaitsForThePostsLock()
    {
        var stop = new StopAfterCommit();
        await using var host = await StartExtractingAsync(services => services.AddSingleton<ISelectorUpdateHook>(stop));
        var shows = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "shows", Selector = Fashion })).ValueOrThrow();
        (await host.Delivery.SetStateAsync(shows.Id, SubscriptionStatus.Suspended)).ValueOrThrow();
        var show = (await host.SaveAsync("fw", Title, Text)).Post.Id;
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, show, "extract-event")).Should().Be(0, "a suspended selector wants nothing");
        host.Clock.Advance(TimeSpan.FromHours(1));
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var write = await writer.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT pg_advisory_xact_lock(hashtextextended('posts',0))", writer, write))
            await hold.ExecuteNonQueryAsync();

        stop.Broker = Extraction(host);
        var changing = host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats }, stop.Token);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        await using (var resume = new NpgsqlCommand("UPDATE scfd.subscriptions SET status='active' WHERE id=@id", writer, write))
        {
            resume.Parameters.AddWithValue("id", shows.Id);
            (await resume.ExecuteNonQueryAsync()).Should().Be(1);
        }
        await write.CommitAsync();
        (await changing.WaitAsync(TimeSpan.FromSeconds(30))).ValueOrThrow();

        (await WorkAsync(host, show, "extract-event")).Should().Be(1, "the pairs are those of the commit, not of the read before the lock");
    }

    [Fact]
    public async Task SelectorUpdate_ShouldReadOnlyTheFoundAndTheMovedPostsUnderThePostsLock()
    {
        await using var host = await StartExtractingAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        await CloneTaggedAsync(host, saved.Post.Id, 5_000);
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using (var analyze = new NpgsqlCommand("ANALYZE scfd.posts; ANALYZE scfd.post_tags; ANALYZE scfd.post_links", connection))
            await analyze.ExecuteNonQueryAsync();
        var now = host.Clock.GetUtcNow();

        Task<long> PagesAsync(bool hasCandidates) => QueryPlan.PagesAsync(connection, PostgresSelectorRepository.QueueExtractionsSql(hasCandidates),
            ("found", new[] { saved.Post.Id }), ("moved", now.AddMinutes(1)), ("types", new[] { "event" }), ("domains", new[] { "sports" }),
            ("since", null), ("limit", 1_000), ("now", now), ("due", now));

        long every = await PagesAsync(hasCandidates: false), some = await PagesAsync(hasCandidates: true);

        some.Should().BeLessThan(100).And.BeLessThan(every / 10, "every post write waits while the change reads under the lock");
    }

    [Fact]
    public async Task SelectorUpdate_ShouldHoldItsExtractionsBack_WhileAnotherHostMayStillUseTheOlderPairs()
    {
        await using var host = await StartExtractingAsync();
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 1);
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats })).ValueOrThrow();

        (await Extraction(host).ProcessDueAsync()).Should().Be(0, "a worker with cached pairs would remove the row unasked");
        (await WorkAsync(host, flat, "extract-listing")).Should().Be(1);

        host.Clock.Advance(TimeSpan.FromSeconds(21));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(ModelAnswers.Listing()));
        (await Extraction(host).ProcessDueAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Tags_ShouldQueueTheExtraction_WhenAnotherHostAddedTheSelectorAMomentAgo()
    {
        await using var host = await StartExtractingAsync();
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        // This host read the pairs just before the other one stored the selector.
        (await host.Scoped.GetRequiredService<IPostExtractionDemand>().WantedAsync()).Should().BeEmpty();
        await SubscribeElsewhereAsync(host, new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats });

        await TagFlatsAsync(host, 1);

        (await WorkAsync(host, flat, "extract-listing")).Should().Be(1, "no later pass looks for a post its tags did not queue");
    }

    [Fact]
    public async Task Process_ShouldExtractARowItHolds_WhenASelectorAsksForItAgain()
    {
        await using var host = await StartExtractingAsync(new PostExtractionWant { SubjectType = "event", Domain = "style-fashion" });
        var first = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats })).ValueOrThrow();
        await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 1);
        (await host.Delivery.SetStateAsync(first.Id, SubscriptionStatus.Archived)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromSeconds(11));
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        // The worker holds both rows and asks about the show; meanwhile the tenant subscribes to flats again.
        host.Caller.Respond = _ =>
        {
            host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(ModelAnswers.Listing());
            other.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = host.TenantId, Name = "flats-again", Selector = Flats,
            }).GetAwaiter().GetResult().ValueOrThrow();

            return ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer());
        };

        (await Extraction(host).ProcessDueAsync()).Should().Be(2);
        host.Clock.Advance(TimeSpan.FromSeconds(21));
        await Extraction(host).ProcessDueAsync();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post AND status='done'", ("post", flat))).Should().Be(1);
    }

    [Fact]
    public async Task Process_ShouldLeaveTheRowQueued_WhenASelectorAsksForItWhileItIsRemovedAsUnwanted()
    {
        const long gate = 4711;
        await using var host = await StartExtractingAsync();
        var first = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats })).ValueOrThrow();
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 1);
        (await host.Delivery.SetStateAsync(first.Id, SubscriptionStatus.Archived)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromSeconds(11));
        // The worker's removal stops at its start: after it read the pairs, before it takes a row it does not hold yet.
        await using var holder = new NpgsqlConnection(host.ConnectionString);
        await holder.OpenAsync();
        await using (var hold = new NpgsqlCommand($"""
            CREATE FUNCTION wait_at_gate() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN PERFORM pg_advisory_xact_lock({gate}); RETURN NULL; END';
            CREATE TRIGGER wait_at_gate BEFORE DELETE ON scfd.post_work FOR EACH STATEMENT EXECUTE FUNCTION wait_at_gate();
            SELECT pg_advisory_lock({gate})
            """, holder))
            await hold.ExecuteNonQueryAsync();
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        var processing = Extraction(host).ProcessDueAsync();
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var subscribing = other.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "flats-again", Selector = Flats,
        });
        await Task.WhenAny(subscribing, PostsLock.WaitForWaitersAsync(host.ConnectionString, 2));
        await using (var release = new NpgsqlCommand($"SELECT pg_advisory_unlock({gate})", holder))
            await release.ExecuteNonQueryAsync();
        await processing.WaitAsync(TimeSpan.FromSeconds(30));
        (await subscribing.WaitAsync(TimeSpan.FromSeconds(30))).ValueOrThrow();

        (await WorkAsync(host, flat, "extract-listing")).Should().Be(1, "nothing looks again for a post whose row is gone");
    }

    [Fact]
    public async Task SelectorUpdate_ShouldLeaveItsTriesToARowThatFails()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = a.TenantId, Name = "a-flats", Selector = Flats })).ValueOrThrow();
        var givenUp = await SaveFlatAsync(host, a);
        await TagFlatsAsync(host, 1);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);
        for (int day = 0; day < 20; day++)
        {
            await Extraction(host).ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
        var failing = await SaveFlatAsync(host, a, "house", "House for sale", "Sotiladi: hovli uy, 6 sotix, Chilonzor tumani.");
        await TagFlatsAsync(host, 1);
        await Extraction(host).ProcessDueAsync();

        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "b-flats", Selector = Flats })).ValueOrThrow();

        Task<string> RowAsync(Guid post) => host.ScalarAsync<string>("""
            SELECT attempts || ':' || COALESCE(last_error,'-') || ':' || CASE WHEN not_before='infinity' THEN 'parked' WHEN not_before>@due THEN 'later' ELSE 'soon' END
            FROM scfd.post_work WHERE post_id=@post AND kind='extract-listing'
            """, ("post", post), ("due", host.Clock.GetUtcNow().AddMinutes(1)));
        (await RowAsync(givenUp)).Should().Be("12:badRequest:parked", "another tenant's selector asks for nothing new about it");
        (await RowAsync(failing)).Should().Be("1:badRequest:later", "its next try keeps its wait");
    }

    [Fact]
    public async Task Hook_ShouldKeepTheNewerText_WhenAPostChangesWhileItQueues()
    {
        await using var host = await StartExtractingAsync();
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "flats", Selector = Flats })).ValueOrThrow();
        var flat = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 1);
        var hook = host.Scoped.GetServices<ISelectorUpdateHook>().OfType<SelectorExtractionHook>().Single();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.LockPostsAsync(transaction, CancellationToken.None);
        // A write whose new text already has its tags queues that text; it has not committed when the hook reads the posts.
        await using (var write = new NpgsqlCommand("""
            WITH moved AS (UPDATE scfd.posts SET revision=revision+1,base=jsonb_set(base,'{text}','"A newer text."') WHERE id=@post)
            UPDATE scfd.post_work SET content_hash=sha256('newer') WHERE post_id=@post AND kind='extract-listing'
            """, connection, transaction))
        {
            write.Parameters.AddWithValue("post", flat);
            (await write.ExecuteNonQueryAsync()).Should().Be(1);
        }

        var queuing = hook.OnUpdatedAsync(subscription.Id, null, CancellationToken.None);
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        await transaction.CommitAsync();
        await queuing.WaitAsync(TimeSpan.FromSeconds(30));

        (await host.ScalarAsync<bool>("SELECT content_hash=sha256('newer') FROM scfd.post_work WHERE post_id=@post AND kind='extract-listing'", ("post", flat)))
            .Should().BeTrue("a worker removes a row that names a text the post no longer has");
    }

    [Fact]
    public async Task SelectorPair_ShouldQueueExtraction_ForEveryTaggedPostItsPairMatches()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, Name = "a-flats", Selector = Flats,
        })).ValueOrThrow();
        var first = await SaveFlatAsync(host, a);
        var second = await SaveFlatAsync(host, b);
        var third = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;

        await TagFlatsAsync(host, 3);

        foreach (var post in new[] { first, second, third })
            (await WorkAsync(host, post, "extract-listing")).Should().Be(1, "tenant A's selector wants the flat wherever the shared pool stored it");
    }

    [Fact]
    public async Task ConfiguredPair_ShouldStillQueueExtraction_ForEveryContentSource()
    {
        await using var host = await StartExtractingAsync(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, Name = "a-events", Selector = Fashion,
        })).ValueOrThrow();
        var first = await SaveFlatAsync(host, a);
        var second = await SaveFlatAsync(host, b);
        var third = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;

        await TagFlatsAsync(host, 3);

        foreach (var post in new[] { first, second, third })
            (await WorkAsync(host, post, "extract-listing")).Should().Be(1, "the configured list wants the flat from every source");
    }

    [Fact]
    public async Task SelectorUpdate_ShouldBackfillEveryStoredPostItsPairMatches()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        var first = await SaveFlatAsync(host, a);
        var second = await SaveFlatAsync(host, b);
        var third = (await host.SaveAsync("flat", FlatTitle, FlatText)).Post.Id;
        await TagFlatsAsync(host, 3);
        // The configured pair arrives after the tags, so every flat is wanted and none is queued yet.
        host.Scoped.GetRequiredService<IOptionsMonitor<PostExtractionOptions>>().CurrentValue.Wanted
            .Add(new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
        foreach (var post in new[] { first, second, third })
            (await WorkAsync(host, post, "extract-listing")).Should().Be(0);

        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, Name = "a-flats", Selector = Flats,
        })).ValueOrThrow();

        foreach (var post in new[] { first, second, third })
            (await WorkAsync(host, post, "extract-listing")).Should().Be(1, "the new selector backfills every stored flat of the pool");
    }

    [Fact]
    public async Task SelectorUpdate_ShouldReportTheRest_WhenMoreThanTheLimitMatch()
    {
        var warnings = new WarningRecorder();
        await using var host = await StartExtractingAsync(services => services.AddSingleton<ILoggerProvider>(warnings));
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        var tenant = await TenantAsync(host, "tenant-a");
        (await host.Delivery.SubscribeAsync(Wanting(tenant, "within-the-limit"))).ValueOrThrow();

        warnings.Messages.Should().BeEmpty("one post matches and it is queued");

        await CloneTaggedAsync(host, saved.Post.Id, 1_299);
        var subscription = (await host.Delivery.SubscribeAsync(Wanting(tenant, "past-the-limit"))).ValueOrThrow();

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='extract-event'")).Should().Be(1_000, "the limit stays");
        warnings.Messages.Should().ContainSingle().Which.Should().Be(
            $"Selector subscription {subscription.Id} left 300 matching posts without an extraction; queue them with extract backfill --limit 1300");

        (await host.Delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Fashion with { Topics = ["fashion-week"] }, WindowSinceUtc = host.Clock.GetUtcNow().AddDays(-1) })).ValueOrThrow();

        warnings.Messages.Should().HaveCount(2).And.Subject.Last().Should().EndWith("extract backfill --since 2026-11-18T09:00:00Z --limit 1300");
    }

    [Fact]
    public async Task Hook_ShouldCountTheRest_OnlyWhenTheLimitWasReached()
    {
        var warnings = new WarningRecorder();
        await using var host = await StartExtractingAsync(services => services.AddSingleton<ILoggerProvider>(warnings));
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/high-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        var subscription = (await host.Delivery.SubscribeAsync(Wanting(await TenantAsync(host, "tenant-a"), "events"))).ValueOrThrow();
        var hook = host.Scoped.GetServices<ISelectorUpdateHook>().OfType<SelectorExtractionHook>().Single();
        async Task<int> TripsAsync()
        {
            using var trips = new RoundTripCounter();
            await hook.OnUpdatedAsync(subscription.Id, null, CancellationToken.None);

            return trips.Count;
        }

        int within = await TripsAsync();
        await CloneTaggedAsync(host, saved.Post.Id, 1_000);
        int past = await TripsAsync();

        past.Should().Be(within + 1, "the count over every post is one more read");
        warnings.Messages.Should().ContainSingle().Which.Should().Contain("left 1 matching posts");

        await host.ScalarAsync<string>("""
            UPDATE scfd.post_work SET lease_owner='worker',lease_until='infinity'
            WHERE post_id=(SELECT post_id FROM scfd.post_work WHERE kind='extract-event' LIMIT 1) AND kind='extract-event' RETURNING lease_owner
            """);
        await hook.OnUpdatedAsync(subscription.Id, null, CancellationToken.None);

        warnings.Messages.Should().HaveCount(2, "a row a worker holds takes a place in the limit");
    }

    private static SubscriptionDeclaration Wanting(TenantSpace tenant, string name) => new()
    {
        TenantId = tenant.TenantId, Name = name, Selector = Fashion, BackfillModeType = BackfillModeType.Live,
    };

    /// <summary>Copies a tagged post with its link and its answer.</summary>
    private static async Task CloneTaggedAsync(TagsHost host, Guid postId, int count)
    {
        async Task<string> ColumnsAsync(string table, params string[] except) => await host.ScalarAsync<string>("""
            SELECT string_agg(quote_ident(column_name),',' ORDER BY ordinal_position) FROM information_schema.columns
            WHERE table_schema='scfd' AND table_name=@table AND is_generated='NEVER' AND is_identity='NO' AND column_name<>ALL(@except)
            """, ("table", table), ("except", except));
        static string Of(string alias, string columns) => string.Join(",", columns.Split(',').Select(column => $"{alias}.{column}"));
        string posts = await ColumnsAsync("posts", "id", "field_prov");
        string links = await ColumnsAsync("post_links", "id", "post_id", "external_key", "url", "url_key");
        string tags = await ColumnsAsync("post_tags", "post_id");
        (await host.ScalarAsync<long>($"""
            WITH clone AS MATERIALIZED (SELECT gen_random_uuid() AS id,gen_random_uuid() AS link FROM generate_series(1,{count})),
            p AS (INSERT INTO scfd.posts(id,field_prov,{posts})
                SELECT clone.id,replace(p.field_prov::text,l.id::text,clone.link::text)::jsonb,{Of("p", posts)}
                FROM clone CROSS JOIN scfd.posts p JOIN scfd.post_links l ON l.post_id=p.id WHERE p.id=@post RETURNING id),
            l AS (INSERT INTO scfd.post_links(id,post_id,external_key,url,url_key,{links})
                SELECT clone.link,clone.id,md5(clone.id::text),'https://mstar.uz/' || clone.id,decode(md5(clone.id::text),'hex'),{Of("l", links)}
                FROM clone CROSS JOIN scfd.post_links l WHERE l.post_id=@post RETURNING 1),
            t AS (INSERT INTO scfd.post_tags(post_id,{tags}) SELECT clone.id,{Of("t", tags)} FROM clone CROSS JOIN scfd.post_tags t WHERE t.post_id=@post RETURNING 1)
            SELECT (SELECT count(*) FROM p)+(SELECT count(*) FROM l)+(SELECT count(*) FROM t)
            """, ("post", postId))).Should().Be(3L * count);
    }

    [Fact]
    public async Task RemovingASelector_ShouldDropItsDemand_OnlyOnceNoSelectorWantsThePair()
    {
        await using var host = await StartExtractingAsync();
        var a = await TenantAsync(host, "tenant-a");
        var b = await TenantAsync(host, "tenant-b");
        var mine = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = a.TenantId, Name = "a-flats", Selector = Flats,
        })).ValueOrThrow();
        var theirs = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = b.TenantId, Name = "b-flats", Selector = Flats,
        })).ValueOrThrow();
        var demand = (SelectorPostExtractionDemand)host.Scoped.GetRequiredService<IPostExtractionDemand>();
        (await demand.WantedAsync()).Should().Equal(In("listing:real-estate"), "two selectors want one pair, listed once");
        var first = await SaveFlatAsync(host, a);
        await TagFlatsAsync(host, 1);
        (await WorkAsync(host, first, "extract-listing")).Should().Be(1);

        (await host.Delivery.SetStateAsync(mine.Id, SubscriptionStatus.Archived)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromSeconds(11));

        (await demand.WantedAsync()).Should().Equal(In("listing:real-estate"), "the other tenant's selector still wants the pair");
        var second = await SaveFlatAsync(host, b, "house", "House for sale", "Sotiladi: hovli uy, 6 sotix, Chilonzor tumani.");
        await TagFlatsAsync(host, 1);
        (await WorkAsync(host, second, "extract-listing")).Should().Be(1, "B's selector still wants its flat");

        (await host.Delivery.SetStateAsync(theirs.Id, SubscriptionStatus.Archived)).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromSeconds(11));

        (await demand.WantedAsync()).Should().BeEmpty("no active selector wants the pair any more");
        int calls = host.Caller.Requests.Count;
        (await Extraction(host).ProcessDueAsync()).Should().Be(2);

        host.Caller.Requests.Count.Should().Be(calls, "the worker drops the waiting rows unasked");
        (await WorkAsync(host, first, "extract-listing")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post", ("post", first))).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post", ("post", second))).Should().Be(0);
    }

    [Fact]
    public async Task Hook_ShouldStayIdle_WhenTheHostDoesNotExtract()
    {
        await using var host = await PostHost.StartAsync();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery().AddScfdSelectorDemand();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();

        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "ocharo-events", Selector = Fashion,
        })).ValueOrThrow();
        var demand = provider.GetRequiredService<IPostExtractionDemand>();
        (await demand.WantedAsync()).Should().Equal(In("event:style-fashion"));

        (await delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = Sports })).ValueOrThrow();

        (await demand.WantedAsync()).Should().Equal(In("event:sports"),
            "the hook refreshed the cached demand at once, and found no extraction broker to queue with");
    }

    private static async Task<SubscriptionModel> SubscribeAsync(PostHost host, string name, SubscriptionSelector selector) =>
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = name, Selector = selector, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();

    /// <summary>Subscribes through a second host over the same database, with its own cached pairs.</summary>
    private static async Task SubscribeElsewhereAsync(TagsHost host, SubscriptionDeclaration declaration)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
        services.AddScfdPosts().AddScfdDelivery().AddScfdSelectorDemand();
        await using var provider = services.BuildServiceProvider(validateScopes: true);
        await using var scope = provider.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(declaration)).ValueOrThrow();
    }

    /// <summary>Pairs a selector or the configured list wants.</summary>
    private static PostExtractionWant[] In(params string[] pairs) =>
        [.. pairs.Select(pair => pair.Split(':')).Select(parts => new PostExtractionWant { SubjectType = parts[0], Domain = parts[1]})];

    /// <summary>Registers a tenant and a source of its own.</summary>
    private static async Task<TenantSpace> TenantAsync(TagsHost host, string slug)
    {
        var tenant = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = slug })).ValueOrThrow().Id;
        var source = (await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web($"{slug}.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync($"{slug}.uz") },
        })).ValueOrThrow().Id;

        return new TenantSpace(tenant, source, $"{slug}.uz");
    }

    /// <summary>Saves a flat from a tenant's source; by default the same flat the other sources read.</summary>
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

        return (await host.Posts.SaveCaptureAsync(tenant.ContentSource, null, capture,
            PostStoreTests.Envelope(title, text))).ValueOrThrow().Post.Id;
    }

    /// <summary>Tags the waiting posts as real-estate listings.</summary>
    private static async Task TagFlatsAsync(TagsHost host, int count)
    {
        for (int i = 0; i < count; i++)
            host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(count);
    }

    /// <summary>Opens the selector demand over the host's database, with its own cache and no module hook.</summary>
    private static DemandScope Open(PostHost host, params PostExtractionWant[] wanted)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(host.Clock);
        services.AddScfd().Configure(options => options.ConnectionString = host.ConnectionString);
        services.AddFakeFiles();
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

    private sealed record TenantSpace(Guid TenantId, Guid ContentSource, string Domain);

    /// <summary>Starts the tagging host with the extraction pass and the selector's demand.</summary>
    private static Task<TagsHost> StartExtractingAsync(params PostExtractionWant[] wanted) => StartExtractingAsync(static _ => { }, wanted);

    private static async Task<TagsHost> StartExtractingAsync(Action<IServiceCollection> configure, params PostExtractionWant[] wanted)
    {
        var host = await TagsHost.StartAsync(configure: services =>
        {
            configure(services);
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

    /// <summary>Lets the worker make one more pass after a commit, then stops the host before the next hook.</summary>
    private sealed class StopAfterCommit : ISelectorUpdateHook
    {
        private readonly CancellationTokenSource stopping = new();

        internal IPostExtractionBroker? Broker { get; set; }
        internal CancellationToken Token => stopping.Token;

        public Task<SelectorUpdateWrite> OnPreparingAsync(NpgsqlConnection connection, Guid? subscriptionId, SubscriptionSelector selector, DateTimeOffset? windowSinceUtc,
            CancellationToken cancellationToken) => Task.FromResult<SelectorUpdateWrite>((_, _) => Task.CompletedTask);

        public async Task OnUpdatedAsync(Guid subscriptionId, DateTimeOffset? windowSinceUtc, CancellationToken cancellationToken)
        {
            if (Broker is null) return;

            await Broker.ProcessDueAsync(CancellationToken.None);
            await stopping.CancelAsync();
        }
    }

    /// <summary>Records what the extraction hook warns about.</summary>
    private sealed class WarningRecorder : ILoggerProvider, ILogger
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> messages = new();

        internal IReadOnlyList<string> Messages => [.. messages];
        public ILogger CreateLogger(string categoryName) => categoryName == typeof(SelectorExtractionHook).FullName ? this : NullLogger.Instance;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) messages.Enqueue(formatter(state, exception));
        }
        public void Dispose() { }
    }

    private static IPostExtractionBroker Extraction(TagsHost host) => host.Scoped.GetRequiredService<IPostExtractionBroker>();

    private static Task<long> WorkAsync(TagsHost host, Guid postId, string kind) => host.ScalarAsync<long>(Work, ("post", postId), ("kind", kind));
}
