using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Extraction;
using Scfd.Api.Marketplace;
using Scfd.Api.Ocharo;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace ScfdSources.Tests.E2E;

/// <summary>The listing route on the deployed host, for Haven's OLX searches and an Afisha post.</summary>
public sealed class ListingRouteTests
{
    private const string Title = "2 xonali kvartira";
    private const string Text = "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga. Depozit: 500 USD.";
    private const string AiEnabled = "Scfd:Processing:Ai:Enabled";
    private const string Work = "SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind";

    [Fact]
    public async Task Host_ShouldBindHavensWantedPairBesideOcharos()
    {
        await using var stack = await StartAsync();

        var options = stack.Host.Services.GetRequiredService<IOptions<PostExtractionOptions>>().Value;

        options.Wanted.Should().Equal(new PostExtractionWant { SubjectType = "event", Domain = "style-fashion" },
            new PostExtractionWant { SubjectType = "listing", Domain = "real-estate" });
    }

    [Fact]
    public async Task SaveAd_ShouldTagInCodeAndQueueExtraction_WhenHavenProcessingIsAuto()
    {
        await using var stack = await StartAsync();
        var haven = await SetupHavenAsync(stack, "auto");

        var expected = new Dictionary<string, string>
        {
            ["apartments-rent"] = "real-estate/apartments",
            ["houses-rent"] = "real-estate/houses",
            ["daily-rent"] = "real-estate/real-estate-renting-and-leasing",
        };
        foreach (var (search, node) in expected)
        {
            var ad = await SaveAdAsync(stack, haven, search, "ID" + search[..4]);

            var post = ad.Post;
            post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:" + node, "domain:real-estate");
            post.Base.Tags.Should().OnlyContain(tag => tag.TierLevel == ExtractionTierLevel.Rules && tag.Version == "section-implied@1");
            post.Base.FormatType.Should().BeNull(search);
            post.Base.Extras.Keys.Should().NotContain("postTags");
            (await ScalarAsync<long>(stack, Work, ("post", post.Id), ("kind", "post-tags"))).Should().Be(0, search);
            (await ScalarAsync<long>(stack, Work, ("post", post.Id), ("kind", "extract-listing"))).Should().Be(1, search);
            (await ScalarAsync<string>(stack, "SELECT status || '|' || (model IS NULL) || '|' || (title_en IS NULL) FROM scfd.post_tags WHERE post_id=@post",
                ("post", post.Id))).Should().Be("done|true|true");
        }
        stack.Caller.Requests.Should().BeEmpty("no tagging call went to a model");
    }

    [Fact]
    public async Task PostExtracted_ShouldReachOnlyTheSubscriptionHoldingTheAd_WhenTheAnswerIsDone()
    {
        await using var stack = await StartAsync();
        var haven = await SetupHavenAsync(stack, "auto");
        var apartments = await SaveAdAsync(stack, haven, "apartments-rent", "IDflat");
        var houses = await SaveAdAsync(stack, haven, "houses-rent", "IDhome");
        stack.Caller.Enqueue(ScriptedAiModelCaller.Answer(ModelAnswers.Listing()), ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));

        await using (var scope = stack.Host.Services.CreateAsyncScope())
            (await scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync()).Should().Be(2);

        var flat = await EventsAsync(stack, haven.SubscriptionId("apartments-rent"), expected: 2);

        flat.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);
        flat.Should().OnlyContain(item => item.PostId == apartments.Post.Id);
        var extracted = flat[1];
        var ai = extracted.Data!.Value.GetProperty("base").GetProperty("extras").GetProperty("listingAi");
        ai.GetProperty("schema").GetString().Should().Be("extract-listing@2");
        ai.GetProperty("model").GetString().Should().Be("anthropic/claude-haiku-5-5");
        ai.GetProperty("promptVersion").GetInt32().Should().Be(1);
        ai.GetProperty("revision").GetInt32().Should().Be(extracted.Revision);
        ai.GetProperty("answer").GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(500m);
        ai.GetRawText().Should().NotContain("contacts").And.NotContain("phone");
        extracted.Context.Should().ContainKey("catalog").WhoseValue.Should().Be("haven-rent-res");

        var home = await EventsAsync(stack, haven.SubscriptionId("houses-rent"), expected: 1);

        home.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
        home.Should().HaveCount(1, "the failed answer delivers nothing");
        home.Should().OnlyContain(item => item.PostId == houses.Post.Id);
        (await ScalarAsync<string>(stack, "SELECT status FROM scfd.post_extractions WHERE post_id=@post", ("post", houses.Post.Id))).Should().Be("failed");
        (await EventsAsync(stack, haven.SubscriptionId("daily-rent"))).Should().BeEmpty("a sibling search never receives the other search's ad");
        await using var read = stack.Host.Services.CreateAsyncScope();
        var stored = (await read.ServiceProvider.GetRequiredService<IPostBroker>().GetPostAsync(apartments.Post.Id)).ValueOrThrow();

        stored.Revision.Should().Be(1, "the answer raised no revision");
        stored.Base.Extras.Keys.Should().NotContain("listingAi");
    }

    [Theory]
    [InlineData("manual")]
    [InlineData("off")]
    public async Task SaveAd_ShouldTagInCodeButQueueNothing_WhenProcessingIsManualOrOff(string mode)
    {
        await using var stack = await StartAsync();
        var haven = await SetupHavenAsync(stack, mode);

        var ad = await SaveAdAsync(stack, haven, "apartments-rent", "IDmode");

        ad.Post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/apartments", "domain:real-estate");
        (await ScalarAsync<long>(stack, "SELECT count(*) FROM scfd.post_work WHERE post_id=@post", ("post", ad.Post.Id))).Should().Be(0);
        await using var scope = stack.Host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync()).Should().Be(0);
        stack.Caller.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Selector_ShouldSwitchNoExtractionOn_WhenNoOperatorAsksForItsTopic()
    {
        await using var stack = await StartWantingAsync(("event", "style-fashion"));
        var haven = await SetupHavenAsync(stack, "auto");
        await SaveAdAsync(stack, haven, "apartments-rent", "IDbefore");
        var tenant = await ScalarAsync<Guid>(stack, "SELECT tenant_id FROM scfd.subscriptions WHERE id=@id", ("id", haven.SubscriptionId("apartments-rent")));
        var flats = new SubscriptionSelector { SubjectTypes = [SubjectType.Listing], Domains = [new SelectorDomain { Key = "real-estate" }] };
        await using var scope = stack.Host.Services.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var extraction = scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>();
        Task<long> QueuedAsync() => ScalarAsync<long>(stack, "SELECT count(*) FROM scfd.post_work");

        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration { TenantId = tenant, Name = "flats", Selector = flats })).ValueOrThrow();
        (await QueuedAsync()).Should().Be(0, "a new subscription asks for no stored post");
        (await delivery.SetSelectorAsync(subscription.Id, new SelectorUpdate { Selector = flats with { Topics = ["rent"] } })).ValueOrThrow();
        (await QueuedAsync()).Should().Be(0, "neither does an edited selector");
        (await delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Suspended)).ValueOrThrow();
        (await delivery.SetStateAsync(subscription.Id, SubscriptionStatus.Active)).ValueOrThrow();
        await SaveAdAsync(stack, haven, "houses-rent", "IDafter");
        (await QueuedAsync()).Should().Be(0, "nor for a post that arrives later");
        (await extraction.BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow().Should().Be(0, "a backfill reads the operator's list alone");

        (await extraction.ProcessDueAsync()).Should().Be(0);
        stack.Caller.Requests.Should().BeEmpty();
        (await EventsAsync(stack, subscription.Id, expected: 2)).Select(item => item.Type)
            .Should().Equal([DeliveryEventType.PostNew, DeliveryEventType.PostNew], "the subscription still receives what it matches");
        var preview = (await scope.ServiceProvider.GetRequiredService<ISubscriptionPreviewBroker>()
            .PreviewAsync(new SubscriptionPreviewRequest { TenantId = tenant, Selector = flats })).ValueOrThrow();
        (preview.Matched, preview.Unextracted).Should().Be((2, 2), "and the preview says what is missing");
    }

    [Fact]
    public async Task PostChanged_ShouldSkipOnlyTheMarketplaceSubscription_WhenARevisionChangesOnlyTags()
    {
        await using var stack = await StartAsync();
        var haven = await SetupHavenAsync(stack, "auto");
        var marketplace = haven.SubscriptionId("apartments-rent");
        (await ScalarAsync<string>(stack, "SELECT filter_key FROM scfd.subscriptions WHERE id=@id", ("id", marketplace))).Should().Be("marketplace-listing-v1");
        Guid pipeline = haven.Searches["apartments-rent"].GetProperty("pipelineId").GetGuid();
        Guid tenant = await ScalarAsync<Guid>(stack, "SELECT tenant_id FROM scfd.subscriptions WHERE id=@id", ("id", marketplace));
        Guid unfiltered;
        await using (var scope = stack.Host.Services.CreateAsyncScope())
            unfiltered = (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
            {
                TenantId = tenant, PipelineId = pipeline,
            })).ValueOrThrow().Id;
        var tagging = stack.Host.Services.GetRequiredService<IOptions<PostTagsOptions>>().Value;
        tagging.Enabled = false;
        var ad = await SaveAdAsync(stack, haven, "apartments-rent", "IDquiet");

        ad.Post.Base.Tags.Should().BeEmpty("tagging was off when the ad was saved");
        tagging.Enabled = true;

        await using (var scope = stack.Host.Services.CreateAsyncScope())
        {
            var tags = scope.ServiceProvider.GetRequiredService<IPostTagsBroker>();
            (await tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);
            (await tags.ProcessDueAsync()).Should().Be(1);
        }

        await using var read = stack.Host.Services.CreateAsyncScope();
        var stored = (await read.ServiceProvider.GetRequiredService<IPostBroker>().GetPostAsync(ad.Post.Id)).ValueOrThrow();

        stored.Revision.Should().Be(2, "the backfill's rule tags are a revision of the post");
        stored.Base.Tags.Should().HaveCount(3);
        (await EventsAsync(stack, unfiltered, expected: 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
        (await EventsAsync(stack, marketplace, expected: 1)).Select(item => item.Type).Should().Equal([DeliveryEventType.PostNew],
            "Haven reads the listing, so a revision that only moved the tags is not delivered to it");
    }

    [Fact]
    public async Task SaveAfishaPost_ShouldStillQueueItsTaggingCall()
    {
        await using var stack = await StartAsync();
        await using (var declare = stack.Host.Services.CreateAsyncScope())
            (await declare.ServiceProvider.GetRequiredService<OcharoContentSourceProvisioner>()
                .EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Auto)).ValueOrThrow();

        var run = await RunOcharoAsync(stack, ["setup", "--publisher", "afisha", "--run"]);
        var channel = run.GetProperty("subscriptions").EnumerateArray().First();
        Guid pipelineId = channel.GetProperty("pipelineId").GetGuid();
        Guid runId = run.GetProperty("runs").EnumerateArray().First(item => item.GetProperty("pipelineId").GetGuid() == pipelineId).GetProperty("runId").GetGuid();
        await using var scope = stack.Host.Services.CreateAsyncScope();
        var pipeline = (await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).ValueOrThrow();

        var saved = await SaveAsync(scope.ServiceProvider, pipeline.ContentSourceId, runId, "https://www.afisha.uz/ru/2026/12/01/synthetic-show",
            "synthetic-show", "Moda haftaligi", "Moda haftaligi 12-14 dekabr kunlari bo'ladi.", PostType.Event);

        saved.Post.Base.Tags.Should().BeEmpty("the model has not tagged it yet");
        (await ScalarAsync<long>(stack, Work, ("post", saved.Post.Id), ("kind", "post-tags"))).Should().Be(1);
        (await ScalarAsync<long>(stack, "SELECT count(*) FROM scfd.post_tags WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be(0);
    }

    private static Task<Stack> StartAsync() => StartWantingAsync(("event", "style-fashion"), ("listing", "real-estate"));

    /// <summary>Starts the host with the wanted pairs an operator set.</summary>
    private static async Task<Stack> StartWantingAsync(params (string SubjectType, string Domain)[] wanted)
    {
        var caller = new ScriptedAiModelCaller();
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var settings = new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = database,
            [AiEnabled] = "true",
            ["Ai:Module:RetriesPerModel"] = "0",
            [$"{PostTagsConstants.SectionName}:Enabled"] = "true",
        };
        foreach (var (index, (subjectType, domain)) in wanted.Index())
        {
            settings[$"{PostExtractionConstants.SectionName}:Wanted:{index}:SubjectType"] = subjectType;
            settings[$"{PostExtractionConstants.SectionName}:Wanted:{index}:Domain"] = domain;
        }
        var builder = TestHostBuilder.Compose(settings);
        builder.Services.AddSingleton<IAiModelCaller>(caller);
        var host = builder.BuildOwning(database);
        await host.ConfigureAsync();
        using var draft = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new PromptDraft
        {
            UseCase = "extract-listing", SystemTemplate = "Extract the listing.", UserTemplate = "{{title}}\n{{section}}\n{{attributes}}\n{{text}}", By = "operator",
        }));
        (await PostExtractionVerb.RunAsync(host.Services, ["prompt", "--use-case", "listing", "--file", "-"], draft, TextWriter.Null, TextWriter.Null,
            CancellationToken.None)).Should().Be(0);

        return new Stack(host, caller, database);
    }

    /// <summary>Declares Haven's sources with a mode, then applies its profile with one capture run per search.</summary>
    private static async Task<Haven> SetupHavenAsync(Stack stack, string mode)
    {
        await using (var declare = stack.Host.Services.CreateAsyncScope())
            (await declare.ServiceProvider.GetRequiredService<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Find("haven")!,
                modelProcessing: Enum.Parse<ModelProcessingModeType>(mode, ignoreCase: true))).ValueOrThrow();

        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await MarketplaceSetupVerb.RunAsync(stack.Host.Services, ["setup", "--profile", "haven", "--run"],
            output, error, CancellationToken.None);

        exit.Should().Be(0, error.ToString());
        var root = JsonDocument.Parse(output.ToString().TrimEnd().Split('\n')[^1]).RootElement.Clone();
        return new Haven(
            root.GetProperty("searches").EnumerateArray().ToDictionary(item => item.GetProperty("key").GetString()!, item => item.Clone()),
            root.GetProperty("runs").EnumerateArray().ToDictionary(item => item.GetProperty("pipelineId").GetGuid(), item => item.GetProperty("runId").GetGuid()));
    }

    private static async Task<JsonElement> RunOcharoAsync(Stack stack, string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await OcharoSetupVerb.RunAsync(stack.Host.Services, arguments, output, error, CancellationToken.None);

        exit.Should().Be(0, error.ToString());
        return JsonDocument.Parse(output.ToString().TrimEnd().Split('\n')[^1]).RootElement.Clone();
    }

    /// <summary>Saves an ad through one of Haven's OLX searches, as a capture of that search's queued run.</summary>
    private static async Task<CaptureSaveResult> SaveAdAsync(
        Stack stack,
        Haven haven,
        string search,
        string key)
    {
        var row = haven.Searches[search];
        await using var scope = stack.Host.Services.CreateAsyncScope();

        return await SaveAsync(scope.ServiceProvider, row.GetProperty("contentSourceId").GetGuid(),
            haven.Runs[row.GetProperty("pipelineId").GetGuid()], $"https://www.olx.uz/d/obyavlenie/synthetic-{key}.html", key, $"{Title} {key}", Text,
            PostType.Listing);
    }

    private static async Task<CaptureSaveResult> SaveAsync(
        IServiceProvider services,
        Guid contentSourceId,
        Guid runId,
        string url,
        string key,
        string title,
        string text,
        PostType kind)
    {
        var capture = new Capture
        {
            ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = DateTimeOffset.UtcNow,
            Body = Encoding.UTF8.GetBytes($"{title}\n{text}"), ContentProjection = $"{title}\n{text}", HttpStatus = 200, ContentType = "text/html",
        };
        var envelope = new PostEnvelope
        {
            Type = kind, Title = title, Text = text, Language = new PostLanguage { Code = "uz" },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(contentSourceId, runId, capture, envelope)).ValueOrThrow();
    }

    /// <summary>Pulls a subscription's page once it holds <paramref name="expected"/> events.</summary>
    private static async Task<IReadOnlyList<DeliveryEvent>> EventsAsync(
        Stack stack,
        Guid subscription,
        int expected = 0)
    {
        await using var scope = stack.Host.Services.CreateAsyncScope();

        return (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>()
            .PullUntilAsync(subscription, page => page.Data.Count >= expected, cursor: null, limit: 100)).Data;
    }

    private static Task<T> ScalarAsync<T>(
        Stack stack,
        string sql,
        params (string Name, object Value)[] parameters) =>
        SyncGateHost.ScalarAsync<T>(stack.Database, sql, parameters);

    private sealed record Haven(Dictionary<string, JsonElement> Searches, Dictionary<Guid, Guid> Runs)
    {
        internal Guid SubscriptionId(string search) => Searches[search].GetProperty("subscriptionId").GetGuid();
    }

    private sealed class Stack(
        WebApplication host,
        ScriptedAiModelCaller caller,
        string database) : IAsyncDisposable
    {
        internal WebApplication Host { get; } = host;
        internal ScriptedAiModelCaller Caller { get; } = caller;
        internal string Database { get; } = database;

        public async ValueTask DisposeAsync()
        {
            await Host.DisposeAsync();
        }
    }
}
