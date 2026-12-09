using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;

namespace Scfd.Tests.Integration.Delivery;

[Collection("Post delivery transactions")]
public sealed class SubscriptionPreviewTests
{
    private const string Beauty = "style-fashion/beauty";

    [Fact]
    public async Task Preview_ShouldCountMatchedNoMatchAndPending_InTheWindow()
    {
        await using var host = await PreviewHost.StartAsync();
        await host.SeedAsync(host.PostSourceId, "last-season", "Last season's fair", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromDays(40));
        var fashion = await host.SeedAsync(host.PostSourceId, "fashion-week", "Fashion week", PostType.Event,
            TagsFor("event", "style-fashion/high-fashion"), titleEn: "Tashkent Fashion Week");
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care", "cosmetics"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "untagged", "A fresh post with no answer yet", PostType.Event);

        var preview = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion())));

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

        var preview = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion())));

        preview.Considered.Should().Be(5);
        preview.Matched.Should().Be(2);
        preview.NoMatch.Should().Be(3);
        preview.Clauses.Should().Equal(
            new PreviewClauseCount { Clause = "type", Removes = 1 },
            new PreviewClauseCount { Clause = "domain:style-fashion", Adds = 1 },
            new PreviewClauseCount { Clause = "topic:fashion-show", Adds = 1 },
            new PreviewClauseCount { Clause = $"except:{Beauty}", Removes = 1 });

        var limited = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = 1 }));

        limited.Samples.Should().ContainSingle().Which.Clauses.Should().Equal("type:event", "topic:fashion-show");

        var none = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion()) with { Samples = 0 }));

        none.Samples.Should().BeEmpty();
        none.Matched.Should().Be(2);
    }

    [Fact]
    public async Task Preview_ShouldListNearMisses_WithTheRelaxationThatAdmitsThem()
    {
        await using var host = await PreviewHost.StartAsync();
        await SeedClauseCasesAsync(host);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var unsure = await host.SeedAsync(host.PostSourceId, "unsure", "An unsure post", PostType.Event, TagsFor(null, "style-fashion/high-fashion"));

        var preview = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion())));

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
        await host.SeedAsync(host.PostSourceId, "past-show", "A past show", PostType.Event, [.. TagsFor("event", "style-fashion/high-fashion"), "timeframe:past"]);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "marathon-show", "A fashion marathon", PostType.Event, TagsFor("event", "style-fashion/high-fashion", "marathon"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "upcoming-show", "An upcoming show", PostType.Event, [.. TagsFor("event", "style-fashion/high-fashion"), "timeframe:upcoming"]);
        var selector = new SubscriptionSelector
        {
            SubjectTypes = [SubjectType.Event], Domains = [new SelectorDomain { Key = "style-fashion" }],
            ExcludeDomains = [Beauty], ExcludeTopics = ["marathon"], ExcludeTimeframes = [PostTimeframeType.Past],
        };

        var preview = PostHost.Value(await host.Preview.PreviewAsync(host.Request(selector)));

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
    public async Task Preview_ShouldBreakCountsDownByPostSource()
    {
        await using var host = await PreviewHost.StartAsync();
        var publisher = PostHost.Value(await host.Publishers.DeclarePostPublisherAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "publisher_a", Name = "Publisher A", Description = "The first test publisher." }));
        var postSourceA = await host.PostSourceAsync("a.example");
        PostHost.Value(await host.Registry.UpdatePostSourceAsync(postSourceA, new PostSourceUpdate { Name = "Source A", PostPublisherId = publisher.Id }));
        var postSourceB = await host.PostSourceAsync("b.example");
        var sitePublisherId = PostHost.Value(await host.Registry.GetPostSourceAsync(postSourceB)).PostPublisherId;
        await host.SeedAsync(postSourceA, "a-fashion", "A fashion fair", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(postSourceA, "a-untagged", "An untagged fair", PostType.Event);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(postSourceB, "b-fashion", "Another fashion fair", PostType.Event, TagsFor("event", "style-fashion/womens-fashion"));

        var all = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion())));

        all.PostSources.Should().Equal(
            new PreviewPostSourceCount { PostSourceId = postSourceA, Name = "Source A", PostPublisherId = publisher.Id, Considered = 2, Matched = 1, Pending = 1 },
            new PreviewPostSourceCount { PostSourceId = postSourceB, Name = "b.example", PostPublisherId = sitePublisherId, Considered = 1, Matched = 1 });

        var publisherOnly = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PostPublisherId = publisher.Id }] },
        })));

        publisherOnly.Considered.Should().Be(3);
        publisherOnly.NoMatch.Should().Be(1);
        publisherOnly.PostSources.Select(row => row.PostSourceId).Should().Equal(postSourceA);

        var withoutA = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            PostSources = new SelectorPostSources { Exclude = [new SelectorPostSourceRef { PostSourceId = postSourceA }] },
        })));

        withoutA.Matched.Should().Be(1);
        withoutA.PostSources.Should().ContainSingle().Which.PostSourceId.Should().Be(postSourceB);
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

        PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = now.AddDays(-SelectorRules.MaxWindowDays) }))
            .Considered.Should().Be(0);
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
            PostSources = new SelectorPostSources { Exclude = [new SelectorPostSourceRef { PostPublisherId = Guid.NewGuid() }] },
        })), AppErrorType.Validation);
        Refused(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PipelineId = Guid.NewGuid() }] },
        })), AppErrorType.Validation);

        PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion() with
        {
            PostSources = new SelectorPostSources { Include = [new SelectorPostSourceRef { PipelineId = host.PipelineId }, new SelectorPostSourceRef { PostSourceId = host.PostSourceId }] },
        }))).Considered.Should().Be(0);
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

        var preview = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion())));

        preview.Considered.Should().Be(5000);
        preview.IsTruncated.Should().BeTrue();

        var narrow = PostHost.Value(await host.Preview.PreviewAsync(host.Request(Fashion()) with { SinceUtc = host.Clock.GetUtcNow().AddSeconds(-10) }));

        narrow.Considered.Should().Be(10);
        narrow.IsTruncated.Should().BeFalse();
    }

    /// <summary>Seeds, oldest to newest, a marathon, a beauty expo, a high-fashion event, a beauty expo with a fashion show
    /// and a listing, all tagged as Layer 1 would.</summary>
    private static async Task SeedClauseCasesAsync(PreviewHost host)
    {
        await host.SeedAsync(host.PostSourceId, "marathon", "A marathon", PostType.Event, TagsFor("event", "sports/running", "marathon"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "beauty-expo", "Beauty expo", PostType.Event, TagsFor("event", $"{Beauty}/skin-care", "cosmetics", "skin-care"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "high-fashion", "High fashion event", PostType.Event, TagsFor("event", "style-fashion/high-fashion"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "beauty-show", "Beauty show", PostType.Event, TagsFor("event", $"{Beauty}/makeup-and-accessories", "cosmetics", "fashion-show"));
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SeedAsync(host.PostSourceId, "listing", "A listing", PostType.Event, TagsFor("listing", "style-fashion/high-fashion"));
    }

    private static SubscriptionSelector Fashion() => new()
    {
        SubjectTypes = [SubjectType.Event],
        Domains = [new SelectorDomain { Key = "style-fashion", Except = [Beauty] }],
        Topics = ["fashion-show"],
    };

    /// <summary>Lists the Layer 1 tags an answer writes: the type unless it is null, each domain node with its ancestors,
    /// then the topics.</summary>
    private static IReadOnlyList<string> TagsFor(string? type, string domain, params string[] topics) =>
    [
        .. type is null ? [] : new[] { "type:" + type },
        .. PostTagsOverlay.Lineage(domain).Select(node => "domain:" + node),
        .. topics.Select(topic => "topic:" + topic),
    ];

    private static void Refused(Result<SubscriptionPreviewModel> result, AppErrorType type) =>
        result.Should().BeOfType<Result<SubscriptionPreviewModel>.Failure>().Which.Error.Type.Should().Be(type);

    /// <summary>The module wired as a Form 1 consumer wires it, with the preview, over a fresh database.</summary>
    private sealed class PreviewHost(ServiceProvider services, AsyncServiceScope scope, string connectionString, FakeTimeProvider clock) : IAsyncDisposable
    {
        internal FakeTimeProvider Clock { get; } = clock;
        internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
        internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        internal IPostPublisherDeclarations Publishers => scope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
        internal ISubscriptionPreviewBroker Preview => scope.ServiceProvider.GetRequiredService<ISubscriptionPreviewBroker>();
        internal Guid TenantId { get; private set; }
        internal Guid PostSourceId { get; private set; }
        internal Guid PipelineId { get; private set; }

        internal static async Task<PreviewHost> StartAsync()
        {
            var connectionString = (await PostgresServer.SharedAsync()).NewDatabase("preview");
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 9, 0, 0, TimeSpan.Zero));
            var registration = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
            registration.AddScfd().Configure(options => options.ConnectionString = connectionString);
            registration.AddScfdPosts().AddScfdSubscriptionPreview();
            var provider = registration.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("test");
            var host = new PreviewHost(provider, provider.CreateAsyncScope(), connectionString, clock);
            host.TenantId = PostHost.Value(await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).Id;
            host.PostSourceId = await host.PostSourceAsync("mstar.uz");
            host.PipelineId = PostHost.Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                PostSourceId = host.PostSourceId,
                Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
            })).Id;

            return host;
        }

        internal SubscriptionPreviewRequest Request(SubscriptionSelector selector) =>
            new() { TenantId = TenantId, Selector = selector };

        internal async Task<Guid> PostSourceAsync(string handle) =>
            PostHost.Value(await Registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
            {
                Spec = PostSourceSpecs.FromLegacy(PostSourceFamily.Site, handle),
                PostPublisherId = await Registry.Declarer().PublisherIdAsync(handle),
            })).Id;

        /// <summary>Saves one capture whose envelope carries the Layer 1 tags, as a resolved answer would; captures that name
        /// the same <paramref name="origin"/> resolve to one post.</summary>
        internal async Task<Guid> SeedAsync(Guid postSourceId, string key, string title, PostType kind, IReadOnlyList<string>? tags = null, string? titleEn = null,
            string? origin = null)
        {
            var capture = new Capture
            {
                ExternalKey = key, Url = $"https://seed.example/{key}", RequestUrl = $"https://seed.example/{key}", FinalUrl = $"https://seed.example/{key}",
                CapturedAtUtc = Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes($"{title} {key}"), ContentProjection = $"{title} {key}",
                HttpStatus = 200, ContentType = "text/html", OriginKey = origin,
            };
            var saved = PostHost.Value(await Posts.SaveCaptureAsync(postSourceId, null, capture,
                Envelope(title, capture.ContentProjection, kind, tags ?? [], titleEn)));

            return saved.Post.Id;
        }

        internal static PostEnvelope Envelope(string title, string text, PostType kind, IReadOnlyList<string> tags, string? titleEn) => new()
        {
            Type = kind, Title = title, Text = text, Language = new PostLanguage { Code = "en" },
            Tags = [.. tags.Select(tag => new PostTag { Tag = tag, Score = 0.9, TierLevel = ExtractionTierLevel.SmallModel })],
            Extras = titleEn is null ? new Dictionary<string, JsonElement>()
                : new Dictionary<string, JsonElement> { [PostTagsConstants.ExtrasNamespace] = JsonSerializer.SerializeToElement(new { titleEn }) },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        internal async Task<T> ScalarAsync<T>(string sql)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);

            return (T)(await command.ExecuteScalarAsync())!;
        }

        internal async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
        {
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
            await command.ExecuteNonQueryAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await services.DisposeAsync();
        }
    }
}
