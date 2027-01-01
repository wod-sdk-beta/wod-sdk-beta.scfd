using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Handlers;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Delivery.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Delivery;

[Collection("Post delivery transactions")]
public sealed class SubscriptionPreviewTests
{
    private const string Beauty = "style-fashion/beauty";

    [Fact]
    public async Task Preview_ShouldCountMatchedNoMatchAndPending_InTheWindow()
    {
        await using var host = await PreviewHost.StartAsync();
        await host.SeedAsync(host.ContentSourceId, "last-season", "Last season's fair", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromDays(40));
        var fashion = await host.SeedAsync(host.ContentSourceId, "fashion-week", "Fashion week", PostType.Event,
            TagsFor("event", "style-fashion/high-fashion"), titleEn: "Tashkent Fashion Week");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care", "cosmetics"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "untagged", "A fresh post with no answer yet", PostType.Event);

        var preview = (await host.Preview.PreviewAsync(host.Request(Fashion()))).ValueOrThrow();

        preview.SinceUtc.Should().Be(host.Clock.GetUtcNow().AddDays(-SelectorRules.DefaultWindowDays));
        preview.Considered.Should().Be(3);
        preview.Tagged.Should().Be(2);
        preview.Matched.Should().Be(1);
        preview.NoMatch.Should().Be(1);
        preview.Pending.Should().Be(1);
        preview.IsTruncated.Should().BeFalse();
        var sample = preview.Samples.Should().ContainSingle().Subject;
        sample.PostId.Should().Be(fashion);
        sample.Revision.Should().Be(1);
        sample.VerdictType.Should().Be(SelectorVerdictType.Match);
        sample.Clauses.Should().Equal("type:event", "domain:style-fashion");
        sample.Title.Should().Be("Fashion week");
        sample.TitleEn.Should().Be("Tashkent Fashion Week");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscriptions")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(0);
    }

    [Fact]
    public async Task Preview_ShouldCountWhatEachClauseAddsAndRemoves()
    {
        await using var host = await PreviewHost.StartAsync();
        await SeedClauseCasesAsync(host);

        var preview = (await host.Preview.PreviewAsync(host.Request(Fashion()))).ValueOrThrow();

        preview.Considered.Should().Be(5);
        preview.Matched.Should().Be(2);
        preview.NoMatch.Should().Be(3);
        preview.Clauses.Should().Equal(
            new PreviewClauseCount { Clause = "type", Removes = 1 },
            new PreviewClauseCount { Clause = "domain:style-fashion", Adds = 1 },
            new PreviewClauseCount { Clause = "topic:fashion-show", Adds = 1 },
            new PreviewClauseCount { Clause = $"except:{Beauty}", Removes = 1 });

        var limited = (await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = 1 })).ValueOrThrow();

        limited.Samples.Should().ContainSingle().Which.Clauses.Should().Equal("type:event", "topic:fashion-show");

        var none = (await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = 0 })).ValueOrThrow();

        none.Samples.Should().BeEmpty();
        none.Matched.Should().Be(2);
    }

    [Fact]
    public async Task Preview_ShouldListNearMisses_WithTheRelaxationThatAdmitsThem()
    {
        await using var host = await PreviewHost.StartAsync();
        await SeedClauseCasesAsync(host);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var unsure = await host.SeedAsync(host.ContentSourceId, "unsure", "An unsure post", PostType.Event, TagsFor(null, "style-fashion/high-fashion"));

        var preview = (await host.Preview.PreviewAsync(host.Request(Fashion()))).ValueOrThrow();

        preview.Pending.Should().Be(1);
        preview.NearMisses.Select(post => post.Title).Should().Equal("A listing", "Beauty expo");
        preview.NearMisses.Select(post => string.Join(',', post.Clauses)).Should().Equal("type", $"except:{Beauty}");
        preview.NearMisses.Should().OnlyContain(post => post.VerdictType == SelectorVerdictType.NoMatch);
        preview.NearMisses.Select(post => post.PostId).Should().NotContain(unsure);
        preview.NearMisses.Select(post => post.Title).Should().NotContain("A marathon");
    }

    [Fact]
    public async Task Preview_ShouldCountWhatEachVetoRemoves_ForDomainTopicAndTimeframe()
    {
        await using var host = await PreviewHost.StartAsync();
        await host.SeedAsync(host.ContentSourceId, "past-show", "A past show", PostType.Event, [.. TagsFor("event", "style-fashion/high-fashion"), "timeframe:past"]);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "marathon-show", "A fashion marathon", PostType.Event, TagsFor("event", "style-fashion/high-fashion", "marathon"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "upcoming-show", "An upcoming show", PostType.Event, [.. TagsFor("event", "style-fashion/high-fashion"), "timeframe:upcoming"]);
        var selector = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }],
            ExcludeDomains = [Beauty], ExcludeTopics = ["marathon"], ExcludeTimeframes = [PostTimeframeType.Past],
        };

        var preview = (await host.Preview.PreviewAsync(host.Request(selector))).ValueOrThrow();

        preview.Matched.Should().Be(1);
        preview.NoMatch.Should().Be(3);
        preview.Clauses.Should().Equal(
            new PreviewClauseCount { Clause = "type" },
            new PreviewClauseCount { Clause = "domain:style-fashion", Adds = 1 },
            new PreviewClauseCount { Clause = $"exclude-domain:{Beauty}", Removes = 1 },
            new PreviewClauseCount { Clause = "exclude-topic:marathon", Removes = 1 },
            new PreviewClauseCount { Clause = "exclude-timeframe:past", Removes = 1 });
        preview.NearMisses.Select(post => string.Join(',', post.Clauses)).Should().Equal("exclude-topic:marathon", $"exclude-domain:{Beauty}", "exclude-timeframe:past");
    }

    [Fact]
    public async Task Preview_ShouldBreakCountsDownByContentSource()
    {
        await using var host = await PreviewHost.StartAsync();
        var contentSourceA = await host.ContentSourceAsync("a.example", name: "Source A", publisher: "publisher_a");
        var publisherId = await host.Registry.Declarer().PublisherIdAsync("publisher_a");
        var contentSourceB = await host.ContentSourceAsync("b.example");
        var sitePublisherId = (await host.Registry.GetContentSourceAsync(contentSourceB)).ValueOrThrow().ContentPublisherId;
        await host.SeedAsync(contentSourceA, "a-fashion", "A fashion fair", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(contentSourceA, "a-untagged", "An untagged fair", PostType.Event);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(contentSourceB, "b-fashion", "Another fashion fair", PostType.Event, TagsFor("event", "style-fashion/womens-fashion"));

        var all = (await host.Preview.PreviewAsync(host.Request(Fashion()))).ValueOrThrow();

        all.ContentSources.Should().Equal(
            new PreviewContentSourceCount { ContentSourceId = contentSourceA, Name = "Source A", ContentPublisherId = publisherId, Considered = 2, Matched = 1, Pending = 1 },
            new PreviewContentSourceCount { ContentSourceId = contentSourceB, Name = "b.example", ContentPublisherId = sitePublisherId, Considered = 1, Matched = 1 });

        var publisherOnly = (await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { ContentPublisherId = publisherId }] },
        }))).ValueOrThrow();

        publisherOnly.Considered.Should().Be(3);
        publisherOnly.NoMatch.Should().Be(1);
        publisherOnly.ContentSources.Select(row => row.ContentSourceId).Should().Equal(contentSourceA);

        var withoutA = (await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            ContentSources = new SelectorContentSources { Exclude = [new SelectorContentSourceRef { ContentSourceId = contentSourceA }] },
        }))).ValueOrThrow();

        withoutA.Matched.Should().Be(1);
        withoutA.ContentSources.Should().ContainSingle().Which.ContentSourceId.Should().Be(contentSourceB);
    }

    [Fact]
    public async Task Preview_ShouldRefuseAnUnknownTenant_AndAWindowOverAYear()
    {
        await using var host = await PreviewHost.StartAsync();
        var now = host.Clock.GetUtcNow();

        Refused(await host.Preview.PreviewAsync(host.Request(Fashion()) with { TenantId = Guid.NewGuid() }), AppErrorType.NotFound);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays).AddMinutes(-1) }), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = now.AddMinutes(1) }), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = 51 }), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = -1 }), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(new SubscriptionSelector { SubjectTypes = [(SubjectType)99] })), AppErrorType.Validation);

        (await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays) })).ValueOrThrow()
            .Considered.Should().Be(0);
    }

    [Fact]
    public async Task Preview_ShouldRefuseACaller_WhoNamesAnotherTenant()
    {
        await using var host = await PreviewHost.StartAsync();
        var other = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "other", Name = "Other" })).ValueOrThrow().Id;
        var handler = new SubscriptionPreviewRequestHandler(host.Preview);
        var query = new PreviewSubscriptionQuery(host.Request(Fashion()), new Caller(IsOperator: false, host.TenantId));

        foreach (var stranger in new[] { null, new Caller(IsOperator: false, other), new Caller(IsOperator: false, TenantId: null) })
            (await handler.HandleAsync(query with { Caller = stranger }, CancellationToken.None))
                .Should().BeOfType<AppResult<SubscriptionPreviewModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.NotFound);

        (await handler.HandleAsync(query, CancellationToken.None)).Should().BeOfType<AppResult<SubscriptionPreviewModel>.Success>();
        (await handler.HandleAsync(query with { Caller = new Caller(IsOperator: true, TenantId: null) }, CancellationToken.None))
            .Should().BeOfType<AppResult<SubscriptionPreviewModel>.Success>();
    }

    [Fact]
    public async Task Preview_ShouldRefuseUnknownTaxonomyKeys_AndUnknownRefs()
    {
        await using var host = await PreviewHost.StartAsync();

        Refused(await host.Preview.PreviewAsync(host.Request(new SubscriptionSelector
        {
            Domains = [new SelectorDomain { Key = "style-fashion/no-such-node" }],
        })), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(new SubscriptionSelector
        {
            Domains = [new SelectorDomain { Key = "style-fashion", Except = ["style-fashion/no-such-node"] }],
        })), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(new SubscriptionSelector { ExcludeDomains = ["no-such-domain"] })), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            ContentSources = new SelectorContentSources { Exclude = [new SelectorContentSourceRef { ContentPublisherId = Guid.NewGuid() }] },
        })), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { PipelineId = Guid.NewGuid() }] },
        })), AppErrorType.Validation);

        (await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            ContentSources = new SelectorContentSources { Include = [new SelectorContentSourceRef { PipelineId = host.PipelineId }, new SelectorContentSourceRef { ContentSourceId = host.ContentSourceId }] },
        }))).ValueOrThrow().Considered.Should().Be(0);
    }

    [Fact]
    public async Task Preview_ShouldJudgeAtMostFiveThousandPosts_AndSayTruncated()
    {
        await using var host = await PreviewHost.StartAsync();
        var envelope = StoreJson.Write(PreviewHost.Envelope("Bulk", "Bulk text", PostType.Event, TagsFor("event", "style-fashion/high-fashion"), null));
        await host.ExecuteAsync("""
            INSERT INTO scfd.posts(id,kind,status,state_since,base,field_prov,first_seen_at,last_updated_at)
            SELECT gen_random_uuid(),'event','live',@now,CAST(@base AS jsonb),'{}',@now,@now - make_interval(secs => g)
            FROM generate_series(1,5001) g
            """, ("now", host.Clock.GetUtcNow()), ("base", envelope));

        var preview = (await host.Preview.PreviewAsync(host.Request(Fashion()))).ValueOrThrow();

        preview.Considered.Should().Be(5000);
        preview.IsTruncated.Should().BeTrue();

        var narrow = (await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = host.Clock.GetUtcNow().AddSeconds(-10) })).ValueOrThrow();

        narrow.Considered.Should().Be(10);
        narrow.IsTruncated.Should().BeFalse();
    }

    [Fact]
    public async Task PreviewAndDiff_ShouldCountTheMatchesNoOperatorAsksToExtract()
    {
        const string Apparel = "business-and-finance/industries/apparel-industry";
        await using var host = await PostExtractionTests.StartAsync(true, services => services.AddScfdSubscriptionPreview().AddScfdSubscriptionOperations(),
            PostExtractionTests.Want("event", "style-fashion"));
        var closed = await host.ContentSourceAsync("closed.uz");
        async Task<Guid> TaggedAsync(
            string key,
            string type,
            string node,
            Guid source,
            string domain)
        {
            var post = (await host.SaveAsync(key, $"Title {key}", $"Text {key}.", source, domain)).Post.Id;
            host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(type, [new { node, primary = true }])));
            (await host.Tags.ProcessDueAsync()).Should().Be(1);

            return post;
        }
        await TaggedAsync("queued", "event", "style-fashion/high-fashion", host.ContentSourceId, "mstar.uz");
        await TaggedAsync("news", "other", "style-fashion/high-fashion", host.ContentSourceId, "mstar.uz");
        await TaggedAsync("unwanted", "event", Apparel, host.ContentSourceId, "mstar.uz");
        var named = await TaggedAsync("named", "event", Apparel, host.ContentSourceId, "mstar.uz");
        await TaggedAsync("closed", "event", "style-fashion/high-fashion", closed, "closed.uz");
        (await ContentSourceRunControls.SetAsync(host.Scoped, closed, isTurnedOn: false)).ValueOrThrow();
        var selector = new SubscriptionSelector { Domains = [new SelectorDomain { Key = "style-fashion" }, new SelectorDomain { Key = Apparel }] };
        var subscription = (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = host.TenantId, Name = "fashion", Selector = selector })).ValueOrThrow();
        async Task CountsAsync(int unextracted, string because)
        {
            var preview = (await host.Scoped.GetRequiredService<ISubscriptionPreviewBroker>().PreviewAsync(new() { TenantId = host.TenantId, Selector = selector })).ValueOrThrow();
            var diff = (await host.Scoped.GetRequiredService<ISubscriptionOperationsBroker>().DiffAsync(new() { SubscriptionId = subscription.Id, FilterKey = "tag:concert" })).ValueOrThrow();
            (preview.Matched, preview.Unextracted).Should().Be((5, unextracted), because);
            (diff.SelectorOnly, diff.Unextracted).Should().Be((5, unextracted), because);
        }

        await CountsAsync(3, "two posts' topic is on no operator's list and one source is off; the queued post and the one that is no event do not count");

        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer()));
        (await PostExtractionTests.Extraction(host).RunAsync(named)).ValueOrThrow().IsStored.Should().BeTrue();
        await CountsAsync(2, "an operator extracted the post by name");

        host.Scoped.GetRequiredService<IOptionsMonitor<PostExtractionOptions>>().CurrentValue.Wanted.Add(PostExtractionTests.Want("event", Apparel));
        await CountsAsync(1, "an operator asks for the topic now");

        (await ContentSourceRunControls.SetAsync(host.Scoped, closed, isTurnedOn: true)).ValueOrThrow();
        await CountsAsync(0, "the source is on again");
    }

    /// <summary>Seeds five posts, oldest to newest, tagged as Layer 1 would: events and a listing.</summary>
    private static async Task SeedClauseCasesAsync(PreviewHost host)
    {
        await host.SeedAsync(host.ContentSourceId, "marathon", "A marathon", PostType.Event, TagsFor("event", "sports/running", "marathon"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care", "cosmetics", "skin-care"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "high-fashion", "High fashion event", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "beauty-show", "Beauty show", PostType.Event, TagsFor("event", $"{Beauty}/makeup-and-accessories", "cosmetics", "fashion-show"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.ContentSourceId, "listing", "A listing", PostType.Event, TagsFor("listing", "style-fashion/high-fashion"));
    }

    private static SubscriptionSelector Fashion()
    {
        return new()
        {
            SubjectTypes = [SubjectType.Event],
            Domains = [new SelectorDomain { Key = "style-fashion", Except = [Beauty] }],
            Topics = ["fashion-show"],
        };
    }

    /// <summary>Lists the Layer 1 tags an answer writes: type, domain nodes with ancestors, topics.</summary>
    private static IReadOnlyList<string> TagsFor(
        string? type,
        string domain,
        params string[] topics)
    {
        return
        [
            .. type is null ? [] : new[] { "type:" + type },
            .. PostTagsOverlay.Lineage(domain).Select(node => "domain:" + node),
            .. topics.Select(topic => "topic:" + topic),
        ];
    }

    private static void Refused(Result<SubscriptionPreviewModel> result, AppErrorType type)
    {
        result.Should().BeOfType<Result<SubscriptionPreviewModel>.Failure>().Which.Error.Type.Should().Be(type);
    }

    /// <summary>The module wired as a Form 1 consumer wires it, with the preview, over a fresh database.</summary>
    private sealed class PreviewHost(
        ServiceProvider services,
        AsyncServiceScope scope,
        TestDatabase database,
        FakeTimeProvider clock) : IAsyncDisposable
    {
        internal FakeTimeProvider Clock { get; } = clock;
        internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
        internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        internal ISubscriptionPreviewBroker Preview => scope.ServiceProvider.GetRequiredService<ISubscriptionPreviewBroker>();
        internal Guid TenantId { get; private set; }
        internal Guid ContentSourceId { get; private set; }
        internal Guid PipelineId { get; private set; }

        internal static async Task<PreviewHost> StartAsync()
        {
            var database = await ScfdTestDatabase.CreateMigratedAsync("preview");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
            var registration = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
            registration.AddScfd().Configure(options => options.ConnectionString = database);
            registration.AddFakeFiles();
            registration.AddScfdPosts().AddScfdSubscriptionPreview();
            var provider = registration.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("test");
            var host = new PreviewHost(provider, provider.CreateAsyncScope(), database, clock);
            host.TenantId = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow().Id;
            host.ContentSourceId = await host.ContentSourceAsync("mstar.uz");
            host.PipelineId = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = host.ContentSourceId,
                Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
            })).ValueOrThrow().Id;

            return host;
        }

        internal SubscriptionPreviewRequest Request(SubscriptionSelector selector)
        {
            return new() { TenantId = TenantId, Selector = selector };
        }

        internal async Task<Guid> ContentSourceAsync(
            string handle,
            string? name = null,
            string? publisher = null)
        {
            return (await Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
            {
                Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap, name) with { ContentPublisherKey = await Registry.Declarer().PublisherKeyAsync(publisher ?? handle) },
            })).ValueOrThrow().Id;
        }

        /// <summary>Saves a capture with Layer 1 tags; one <paramref name="origin"/> is one post.</summary>
        internal async Task<Guid> SeedAsync(
            Guid contentSourceId,
            string key,
            string title,
            PostType kind,
            IReadOnlyList<string>? tags = null,
            string? titleEn = null,
            string? origin = null)
        {
            var capture = new Capture
            {
                ExternalKey = key, Url = $"https://seed.example/{key}", RequestUrl = $"https://seed.example/{key}", FinalUrl = $"https://seed.example/{key}",
                CapturedAtUtc = Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes($"{title} {key}"), ContentProjection = $"{title} {key}",
                HttpStatus = 200, ContentType = "text/html", OriginKey = origin,
            };
            var saved = (await Posts.SaveCaptureAsync(contentSourceId, null, capture,
                Envelope(title, capture.ContentProjection, kind, tags ?? [], titleEn))).ValueOrThrow();

            return saved.Post.Id;
        }

        internal static PostEnvelope Envelope(
            string title,
            string text,
            PostType kind,
            IReadOnlyList<string> tags,
            string? titleEn)
        {
            return new()
            {
                Type = kind, Title = title, Text = text, Language = new PostLanguage { Code = "en" },
                Tags = [.. tags.Select(tag => new PostTag { Tag = tag, Score = 0.9, TierLevel = ExtractionTierLevel.SmallModel })],
                Extras = titleEn is null ? new Dictionary<string, JsonElement>()
                    : new Dictionary<string, JsonElement> { [PostTagsConstants.ExtrasNamespace] = JsonSerializer.SerializeToElement(new { titleEn }) },
                Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
            };
        }

        internal async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        internal async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await services.DisposeAsync();
            await database.DisposeAsync();
        }
    }
}
