using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Runs.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.Integrations.Instagram;

namespace ScfdAdapters.Tests.Integration.Instagram;

[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class InstagramPipelineTests
{
    private const string FakeToken = "synthetic-instagram-pipeline-token";
    private const string CursorA = "opaqueFixtureCursorA";
    private const string CursorB = "opaqueFixtureCursorB";

    [Fact]
    public async Task InstagramRun_ShouldPageByCursorAndUpdatePostsWithoutDuplicateRevisions_WhenUsingTheRealClient()
    {
        await using var fixture = await Fixture.CreateAsync();

        fixture.Services.GetRequiredService<IInstagramClient>().Should().BeOfType<InstagramClient>();
        fixture.Services.GetRequiredService<IInstagramMediaBroker>().Should().BeOfType<InstagramMediaBroker>();

        RunModel firstRun = await fixture.CaptureAsync();

        firstRun.Status.Should().Be(RunStatus.Completed);
        firstRun.Requests.Should().Be(3);
        firstRun.Captured.Should().Be(2);
        firstRun.NewPosts.Should().Be(2);
        fixture.Http.Calls.Should().HaveCount(3);
        Uri.UnescapeDataString(fixture.Http.Calls[1].Uri.Query).Should().Contain($".after({CursorA})");
        Uri.UnescapeDataString(fixture.Http.Calls[2].Uri.Query).Should().Contain($".after({CursorB})");
        fixture.Http.Calls.Should().OnlyContain(call => call.Uri.Host == "graph.facebook.com"
            && call.Authorization == "Bearer " + FakeToken && !call.Uri.AbsoluteUri.Contains(FakeToken));

        var initial = await fixture.PostsAsync();

        initial.Should().HaveCount(2).And.OnlyContain(post => post.Status == PostStatus.Live);
        initial.SelectMany(post => post.Links).Select(link => link.ExternalKey).Should().BeEquivalentTo("instagram:111", "instagram:222");

        var delivery = (await fixture.Services.GetRequiredService<IDeliveryBroker>().PullAsync(fixture.SubscriptionId)).ValueOrThrow();

        delivery.Data.Should().HaveCount(2).And.OnlyContain(item => item.Type == DeliveryEventType.PostNew);

        fixture.Http.MediaSignature = "second-fetch";
        RunModel repeated = await fixture.CaptureAsync();

        repeated.Status.Should().Be(RunStatus.Completed);
        repeated.Captured.Should().Be(0);
        repeated.Unchanged.Should().Be(2);
        (await fixture.PostsAsync()).Select(post => (post.Id, post.Revision))
            .Should().BeEquivalentTo(initial.Select(post => (post.Id, post.Revision)));

        fixture.Http.FirstCaption = "Fixture publisher note one, with an edited detail.";
        RunModel edited = await fixture.CaptureAsync();

        edited.Status.Should().Be(RunStatus.Completed);
        edited.Captured.Should().Be(1);
        edited.Unchanged.Should().Be(1);

        var changed = await fixture.PostsAsync();

        changed.Should().HaveCount(2);
        PostModel changedPost = changed.Single(post => post.Links.Single().ExternalKey == "instagram:111");
        PostModel before = initial.Single(post => post.Id == changedPost.Id);
        changedPost.Revision.Should().Be(before.Revision + 1);
        changedPost.Base.Text.Should().Be(fixture.Http.FirstCaption);
        changed.Single(post => post.Links.Single().ExternalKey == "instagram:222").Revision
            .Should().Be(initial.Single(post => post.Links.Single().ExternalKey == "instagram:222").Revision);
        fixture.Http.Calls.Should().HaveCount(9);
        (await fixture.Services.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(fixture.PipelineId)).ValueOrThrow()
            .Schedules.Should().BeEmpty();

        await fixture.AssertSanitizedAsync();
    }

    [Fact]
    public async Task InstagramRun_ShouldFailAndKeepExistingPosts_WhenLoginIsRefused()
    {
        await using var fixture = await Fixture.CreateAsync();

        (await fixture.CaptureAsync()).Status.Should().Be(RunStatus.Completed);

        var before = await fixture.PostsAsync();
        fixture.Http.ErrorCode = 190;

        RunModel refused = await fixture.CaptureAsync();

        refused.Status.Should().Be(RunStatus.Failed);
        refused.CompletionReasonType.Should().Be(RunReasonType.SourceOutcome);
        refused.FetchOutcomeType.Should().Be(FetchOutcomeType.LoginRequired);
        refused.Requests.Should().Be(1);
        refused.Failed.Should().Be(1);
        fixture.Http.Calls.Should().HaveCount(4, "the provider refusal must not trigger transport retries");
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        fixture.Http.Calls.Should().HaveCount(4);

        var after = await fixture.PostsAsync();

        after.Should().OnlyContain(post => post.Status == PostStatus.Live && post.Links.All(link => link.Status == LinkStatus.Live));
        after.Select(post => (post.Id, post.Revision)).Should().BeEquivalentTo(before.Select(post => (post.Id, post.Revision)));

        var health = (await fixture.Services.GetRequiredService<IRunBroker>().HostsAsync()).ValueOrThrow();

        health.Should().ContainSingle().Which.PausedUntilUtc.Should().BeAfter(refused.FinishedAtUtc!.Value);
        await using var connection = new NpgsqlConnection(fixture.Database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT retry_at FROM scfd.step_attempts WHERE run_id=@run", connection);
        command.Parameters.AddWithValue("run", refused.Id);
        (await command.ExecuteScalarAsync()).Should().BeOfType<DateTime>();

        await fixture.AssertSanitizedAsync();
    }

    [Fact]
    public async Task InstagramRun_ShouldResumeItsSavedCursorAfterCooldown_WhenRateLimited()
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.UpdateLimitsAsync(new() { MaxDuration = TimeSpan.FromMinutes(2) });
        fixture.Http.ErrorCode = 4;
        fixture.Http.ErrorCursor = CursorA;
        fixture.Http.AppUsage = """{"call_count":77,"total_cputime":33,"total_time":66,"ignored":"private-header-value"}""";

        RunModel waiting = await fixture.CaptureAsync();

        waiting.Status.Should().Be(RunStatus.Paused);
        waiting.FetchOutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        waiting.CompletionReasonType.Should().BeNull();
        waiting.FinishedAtUtc.Should().BeNull();
        waiting.Captured.Should().Be(1);
        waiting.Requests.Should().Be(2);
        waiting.Pages.Should().Be(1);
        waiting.Failed.Should().Be(0);
        fixture.Http.Calls.Should().HaveCount(2);

        var audit = await fixture.Services.GetRequiredService<PipelineStages>()
            .AuditAsync(waiting.Id, 0, 20, CancellationToken.None);
        var throttled = audit.Single(row => row.OutcomeType == RunAttemptOutcomeType.RateLimited);
        throttled.RetryAtUtc.Should().Be(throttled.FinishedAtUtc!.Value.AddMinutes(20));
        throttled.HttpStatus.Should().Be((short)400);
        throttled.Operations.Single(row => row.Key == "fetch").Result!.Message!.Text.Should().Contain("Meta error code 4");
        fixture.LogRecords.Should().NotContain(record => record.Id.Id == 5102, "77% stays below the pause threshold");
        fixture.LogRecords.Should().NotContain(record => record.Message.Contains("private-header-value", StringComparison.Ordinal));

        fixture.Clock.Advance(TimeSpan.FromMinutes(19));
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        fixture.Http.Calls.Should().HaveCount(2);
        fixture.Http.ErrorCode = null;
        fixture.Http.AppUsage = "{invalid";
        fixture.Clock.Advance(TimeSpan.FromMinutes(1));

        RunModel completed = await fixture.DrainAsync(waiting.Id);

        completed.Status.Should().Be(RunStatus.Completed);
        completed.FetchOutcomeType.Should().BeNull();
        completed.Captured.Should().Be(2);
        completed.NewPosts.Should().Be(2);
        completed.Pages.Should().Be(3);
        completed.Requests.Should().Be(4);
        completed.Failed.Should().Be(0);
        fixture.Http.Calls.Should().HaveCount(4);
        fixture.Http.Calls[2].Uri.Should().Be(fixture.Http.Calls[1].Uri);
        (await fixture.PostsAsync()).Should().HaveCount(2);

        await fixture.AssertSanitizedAsync();
    }

    [Theory]
    [InlineData(null, 30, false)]
    [InlineData("""{"call_count":1,"total_cputime":80,"total_time":2}""", 300, false)]
    [InlineData(null, 30, true)]
    public async Task InstagramRun_ShouldShareTheHourlyBudgetAndCooldown_WhenPipelinesHaveDifferentPublishers(
        string? appUsage,
        int waitSeconds,
        bool olderQueuedPlan)
    {
        await using var fixture = await Fixture.CreateAsync();
        var other = await fixture.DeclarePublisherAsync("secondpublisher");
        var engine = fixture.Services.GetRequiredService<ScfdEngine>();
        var runs = fixture.Services.GetRequiredService<IRunBroker>();
        Guid first = (await runs.StartAsync(fixture.PipelineId)).ValueOrThrow().Id;
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        Guid second = (await runs.StartAsync(other)).ValueOrThrow().Id;
        if (olderQueuedPlan)
        {
            await using var connection = new NpgsqlConnection(fixture.Database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                UPDATE scfd.work_item SET plan_ref=plan_ref #- '{requirements,shouldQueueAtHostPace}' WHERE run_id=@run
                """, connection);
            command.Parameters.AddWithValue("run", second);
            await command.ExecuteNonQueryAsync();
        }
        fixture.Http.AppUsage = appUsage;
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));

        (await engine.ProcessNextAsync()).Should().BeTrue();
        fixture.Http.Calls.Should().ContainSingle();

        var audit = await fixture.Services.GetRequiredService<PipelineStages>().AuditAsync(first, 0, 20, CancellationToken.None);
        var attempt = audit.Should().ContainSingle().Subject;
        if (appUsage is not null)
        {
            attempt.RetryAtUtc.Should().Be(attempt.FinishedAtUtc!.Value.AddSeconds(waitSeconds));
            attempt.Operations.Single(row => row.Key == "fetch").Result!.Message!.Text.Should().Contain("80%");
        }

        fixture.Clock.Advance(TimeSpan.FromSeconds(waitSeconds - 1));
        await using var nextWorker = fixture.OpenWorker();
        var nextEngine = nextWorker.ServiceProvider.GetRequiredService<ScfdEngine>();
        (await nextEngine.ProcessNextAsync()).Should().Be(olderQueuedPlan);

        var waiting = (await runs.GetAsync(second)).ValueOrThrow();

        waiting.Status.Should().Be(olderQueuedPlan ? RunStatus.Paused : RunStatus.Queued);
        waiting.Requests.Should().Be(0);
        fixture.Http.Calls.Should().ContainSingle();

        fixture.Http.AppUsage = "{invalid";
        fixture.Clock.Advance(TimeSpan.FromSeconds(1));
        (await nextEngine.ProcessNextAsync()).Should().BeTrue();
        fixture.Http.Calls.Should().HaveCount(2);
        Uri.UnescapeDataString(fixture.Http.Calls[1].Uri.Query).Should().Contain(".username(secondpublisher)");

        fixture.Clock.Advance(TimeSpan.FromSeconds(30));
        (await engine.ProcessNextAsync()).Should().BeTrue();
        fixture.Http.Calls.Should().HaveCount(3);
        Uri.UnescapeDataString(fixture.Http.Calls[2].Uri.Query).Should().Contain($".after({CursorA})");
    }

    [Theory]
    [InlineData(2, 0, RunReasonType.RequestLimit)]
    [InlineData(null, 3, RunReasonType.SourceOutcome)]
    public async Task InstagramRun_ShouldEndPartial_WhenRateLimitResumesExhaustTheRequestOrRetryBudget(
        int? maximumRequests,
        int resumptions,
        RunReasonType reason)
    {
        await using var fixture = await Fixture.CreateAsync();
        await fixture.UpdateLimitsAsync(new() { MaxRequests = maximumRequests });
        fixture.Http.ErrorCode = 4;
        fixture.Http.ErrorCursor = CursorA;

        RunModel run = await fixture.CaptureAsync();
        for (int attempt = 0; attempt < resumptions; attempt++)
        {
            run.Status.Should().Be(RunStatus.Paused);
            fixture.Clock.Advance(TimeSpan.FromHours(2));
            run = await fixture.DrainAsync(run.Id);
        }

        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(reason);
        run.FetchOutcomeType.Should().Be(FetchOutcomeType.RateLimited);
        run.Captured.Should().Be(1);
        run.Requests.Should().Be(2 + resumptions);
        fixture.Http.Calls.Should().HaveCount(2 + resumptions);

        await fixture.AssertSanitizedAsync();
    }

    [Fact]
    public async Task StartRun_ShouldFailAsCapabilityUnavailable_WhenPostPreviewCaptureTargetsAProfilePipeline()
    {
        await using var fixture = await Fixture.CreateAsync();

        var runs = fixture.Services.GetRequiredService<IRunBroker>();
        var started = (await runs.StartAsync(fixture.PipelineId, WorkType.PostPreviewCapture)).ValueOrThrow();
        var refused = (await runs.GetAsync(started.Id)).ValueOrThrow();

        refused.Status.Should().Be(RunStatus.Failed);
        refused.CompletionReasonType.Should().Be(RunReasonType.SourceOutcome);
        refused.FetchOutcomeType.Should().Be(FetchOutcomeType.CapabilityUnavailable);
        refused.Requests.Should().Be(0);
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        fixture.Http.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task QueuedRun_ShouldKeepItsProfileAndPostPolicy_WhenTheSavedPipelineChanges()
    {
        await using var fixture = await Fixture.CreateAsync();
        Guid queued = await fixture.QueueAsync();
        var registry = fixture.Services.GetRequiredService<IRegistrationBroker>();
        (await registry.UpdatePipelineAsync(fixture.PipelineId, new()
        {
            Name = "Changed after queueing",
            Scope = new() { Url = "https://www.instagram.com/another.publisher/" },
            Limits = new() { MaxItems = 1 }, Schedules = [],
        })).ValueOrThrow();

        RunModel completed = await fixture.DrainAsync(queued);

        completed.Status.Should().Be(RunStatus.Completed);
        completed.Requests.Should().Be(3);
        completed.Captured.Should().Be(2);
        fixture.Http.Calls.Should().HaveCount(3).And.OnlyContain(call =>
            Uri.UnescapeDataString(call.Uri.Query).Contains("business_discovery.username(genericpublisher)", StringComparison.Ordinal));
        Uri.UnescapeDataString(fixture.Http.Calls[0].Uri.Query).Should().Contain("media.limit(4)");
        Uri.UnescapeDataString(fixture.Http.Calls[1].Uri.Query).Should().Contain("media.limit(3)");
        Uri.UnescapeDataString(fixture.Http.Calls[2].Uri.Query).Should().Contain("media.limit(2)");

        PipelineModel saved = (await registry.GetPipelineAsync(fixture.PipelineId)).ValueOrThrow();

        saved.Scope.Url.Should().Be("https://www.instagram.com/another.publisher/");
        saved.Limits.MaxItems.Should().Be(1);

        await fixture.AssertSanitizedAsync();
    }

    [Fact]
    public async Task InstagramRun_ShouldTreatTheLegacyPageBudgetAsAPostBudget_WhenNoPostBudgetIsSet()
    {
        await using var fixture = await Fixture.CreateAsync();
        var registry = fixture.Services.GetRequiredService<IRegistrationBroker>();
        PipelineModel pipeline = (await registry.GetPipelineAsync(fixture.PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [], Limits = new() { PageSize = 1, MaxPages = 1 },
        })).ValueOrThrow();

        RunModel run = await fixture.CaptureAsync();

        run.Requests.Should().Be(1);
        run.Captured.Should().Be(1);
        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        fixture.Http.Calls.Should().ContainSingle();
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        (await fixture.PostsAsync()).Should().ContainSingle();

        await fixture.AssertSanitizedAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InstagramRun_ShouldStopAtThePostBudget_WhenItOverridesLegacyPageLimits(bool malformed)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Http.ShouldIncludeMalformedFirstRecord = malformed;
        fixture.Http.ShouldRepeatFirstRecord = !malformed;
        int maximum = malformed ? 3 : 2;
        var registry = fixture.Services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(fixture.PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [], Limits = new() { MaxItems = maximum, PageSize = 1, MaxPages = 1 },
        })).ValueOrThrow();

        var run = await fixture.CaptureAsync();

        run.Requests.Should().Be(2);
        run.Status.Should().Be(RunStatus.Partial);
        run.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        run.Captured.Should().Be(malformed ? 2 : 1);
        run.Unchanged.Should().Be(malformed ? 0 : 1);
        fixture.Http.Calls.Should().HaveCount(2);
        Uri.UnescapeDataString(fixture.Http.Calls[0].Uri.Query).Should().Contain($"media.limit({maximum})");
        Uri.UnescapeDataString(fixture.Http.Calls[1].Uri.Query).Should().Contain("media.limit(1)");
        (await fixture.Services.GetRequiredService<ScfdEngine>().ProcessNextAsync()).Should().BeFalse();
        (await fixture.PostsAsync()).Should().HaveCount(malformed ? 2 : 1);

        var saved = (await registry.GetPipelineAsync(pipeline.Id)).ValueOrThrow();

        saved.Limits.MaxPages.Should().Be(1);
        saved.Limits.MaxItems.Should().Be(maximum);

        await fixture.AssertSanitizedAsync();
    }

    [Fact]
    public async Task InstagramRun_ShouldHitThePostLimitWithoutSavingAPost_WhenTheExaminedRecordIsMalformed()
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Http.HasOnlyMalformedFirstPage = true;
        var registry = fixture.Services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(fixture.PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [], Limits = new() { MaxItems = 1 },
        })).ValueOrThrow();

        var run = await fixture.CaptureAsync();

        run.Requests.Should().Be(1);
        run.Status.Should().Be(RunStatus.Failed);
        run.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        run.Captured.Should().Be(0);
        run.Failed.Should().Be(1);
        (await fixture.PostsAsync()).Should().BeEmpty();
        fixture.Http.Calls.Should().ContainSingle();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InstagramRun_ShouldContinueAndNotReportSuccess_WhenThePageIsEntirelyMalformed(bool hasEmptySecondPage)
    {
        await using var fixture = await Fixture.CreateAsync();
        fixture.Http.HasOnlyMalformedFirstPage = true;
        fixture.Http.HasEmptySecondPage = hasEmptySecondPage;
        var registry = fixture.Services.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(fixture.PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new()
        {
            Scope = pipeline.Scope, Schedules = [], Limits = new() { MaxItems = 2 },
        })).ValueOrThrow();

        var run = await fixture.CaptureAsync();

        run.Requests.Should().Be(2);
        run.Status.Should().Be(hasEmptySecondPage ? RunStatus.Failed : RunStatus.Partial, "a capture that saved no item has no result");
        run.CompletionReasonType.Should().Be(hasEmptySecondPage ? RunReasonType.DetailFailures : RunReasonType.ItemLimit);
        run.Captured.Should().Be(hasEmptySecondPage ? 0 : 1);
        fixture.Http.Calls.Should().HaveCount(2);
        Uri.UnescapeDataString(fixture.Http.Calls[1].Uri.Query).Should().Contain("media.limit(1)");
    }

    private sealed class Fixture(
        ServiceProvider provider,
        AsyncServiceScope scope,
        TestDatabase database,
        FakeTimeProvider clock,
        ProviderHandler http,
        FakeLoggerProvider logs,
        Guid pipelineId,
        Guid subscriptionId) : IAsyncDisposable
    {
        public IServiceProvider Services => scope.ServiceProvider;
        public string Database => database;
        public FakeTimeProvider Clock => clock;
        public ProviderHandler Http => http;
        public IReadOnlyList<FakeLogRecord> LogRecords => logs.Collector.GetSnapshot();
        public Guid PipelineId => pipelineId;
        public Guid SubscriptionId => subscriptionId;
        public AsyncServiceScope OpenWorker() => provider.CreateAsyncScope();

        public static async Task<Fixture> CreateAsync()
        {
            var database = await ContentSourcePostgres.NewDatabaseAsync();
            var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 17, 9, 0, 0, TimeSpan.Zero));
            var http = new ProviderHandler();
            var logs = new FakeLoggerProvider();
            var services = new ServiceCollection().AddLogging(builder => builder.AddProvider(logs))
                .AddSingleton<TimeProvider>(clock);
            services.AddScfd().Configure(options => options.ConnectionString = database);
            services.AddFakeFiles();
            services.AddScfdFetching();
            services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
            services.AddScfdEngine();
            services.AddScfdInstagram().Configure(options =>
            {
                options.AccessToken = FakeToken;
                options.ProfessionalAccountId = "123456789";
                options.ApiVersion = "v1.0";
            });
            // Only this fixture replaces outbound transport; the real registered client and SCFD brokers stay in use.
            services.AddHttpClient("WoD.Integrations.Instagram").ConfigurePrimaryHttpMessageHandler(() => http);
            var provider = services.BuildServiceProvider(validateScopes: true);
            await provider.MigrateScfdOnStartupAsync("instagram-provider-fixture");
            var scope = provider.CreateAsyncScope();
            var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
            var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "generic-instagram", Name = "Generic Instagram consumer" })).ValueOrThrow();
            var source = (await registry.Declarer(provider).DeclareContentSourceAsync(new ContentSourceRegistration
            {
                Spec = ContentSourceSpecs.Instagram("www.instagram.com") with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("www.instagram.com") },
                ModelProcessingModeType = ModelProcessingModeType.Off,
            })).ValueOrThrow();

            (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should().BeEmpty();

            var pipeline = (await registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = source.Id, Name = "Generic publisher",
                Scope = new() { Url = "https://www.instagram.com/genericpublisher/" },
                Limits = new() { PageSize = 1, MaxPages = 4 },
            })).ValueOrThrow();

            pipeline.Schedules.Should().BeEmpty();

            var subscription = (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new()
            {
                TenantId = tenant.Id, PipelineId = pipeline.Id,
            })).ValueOrThrow();

            http.Calls.Should().BeEmpty();
            return new(provider, scope, database, clock, http, logs, pipeline.Id, subscription.Id);
        }

        public async Task<RunModel> CaptureAsync()
            => await DrainAsync(await QueueAsync());

        public async Task UpdateLimitsAsync(PipelineLimits limits)
        {
            var registry = Services.GetRequiredService<IRegistrationBroker>();
            var pipeline = (await registry.GetPipelineAsync(PipelineId)).ValueOrThrow();
            (await registry.UpdatePipelineAsync(PipelineId, new()
            {
                Scope = pipeline.Scope, Schedules = [], Limits = limits,
            })).ValueOrThrow();
        }

        public async Task<Guid> QueueAsync()
        {
            clock.Advance(TimeSpan.FromHours(1));
            var runs = Services.GetRequiredService<IRunBroker>();

            return (await runs.StartAsync(pipelineId)).ValueOrThrow().Id;
        }

        public async Task<Guid> DeclarePublisherAsync(string username)
        {
            var registry = Services.GetRequiredService<IRegistrationBroker>();
            var source = (await registry.Declarer(Services).DeclareContentSourceAsync(new()
            {
                Spec = ContentSourceSpecs.Instagram(username) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(username) },
                ModelProcessingModeType = ModelProcessingModeType.Off,
            })).ValueOrThrow();

            return (await registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = source.Id, Name = username,
                Scope = new() { Url = $"https://www.instagram.com/{username}/" }, Limits = new() { MaxItems = 1 },
            })).ValueOrThrow().Id;
        }

        public async Task<RunModel> DrainAsync(Guid run)
        {
            for (int item = 0; item < 8; item++)
            {
                clock.Advance(TimeSpan.FromSeconds(31));

                if (!await Services.GetRequiredService<ScfdEngine>().ProcessNextAsync())
                    break;
            }

            return (await Services.GetRequiredService<IRunBroker>().GetAsync(run)).ValueOrThrow();
        }

        public async Task<IReadOnlyList<PostModel>> PostsAsync() =>
            (await Services.GetRequiredService<IPostBroker>().GetAllPostsAsync()).ValueOrThrow();

        public async Task AssertSanitizedAsync()
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                SELECT concat_ws(' ',request_url,final_url,warnings::text,convert_from(body_inline,'UTF8'))
                FROM scfd.captures
                UNION ALL
                SELECT concat_ws(' ',a.message,a.operations::text)
                FROM scfd.step_attempts a JOIN scfd.runs r ON r.id=a.run_id
                UNION ALL
                SELECT coalesce(message,'') FROM scfd.runs
                """, connection);
            await using var reader = await command.ExecuteReaderAsync();
            var persisted = new StringBuilder(JsonSerializer.Serialize(await PostsAsync()));
            while (await reader.ReadAsync())
                persisted.AppendLine(reader.GetString(0));
            string combined = persisted.ToString() + string.Join('\n', LogRecords.Select(record => record.Message));
            combined.Should().NotContain(FakeToken).And.NotContain(CursorA).And.NotContain(CursorB)
                .And.NotContain("?fields=").And.NotContain("access_token=");
        }

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await provider.DisposeAsync();
            await database.DisposeAsync();
        }
    }

    private sealed class ProviderHandler : HttpMessageHandler
    {
        public List<(Uri Uri, string? Authorization)> Calls { get; } = [];
        public string FirstCaption { get; set; } = "Fixture publisher note one.";
        public string MediaSignature { get; set; } = "first-fetch";
        public int? ErrorCode { get; set; }
        public string? ErrorCursor { get; set; }
        public string? AppUsage { get; set; }
        public bool ShouldIncludeMalformedFirstRecord { get; set; }
        public bool ShouldRepeatFirstRecord { get; set; }
        public bool HasOnlyMalformedFirstPage { get; set; }
        public bool HasEmptySecondPage { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Calls.Add((request.RequestUri!, request.Headers.Authorization?.ToString()));
            string query = Uri.UnescapeDataString(request.RequestUri!.Query);

            if (ErrorCode is { } code && (ErrorCursor is null || query.Contains($".after({ErrorCursor})", StringComparison.Ordinal)))
            {
                var response = Response(JsonSerializer.Serialize(new { error = new { code, message = FakeToken + " " + CursorA } }), HttpStatusCode.BadRequest);
                if (code == 4)
                    response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(20));

                return Task.FromResult(response);
            }
            if (query.Contains($".after({CursorB})", StringComparison.Ordinal))
                return Task.FromResult(Response("""{"business_discovery":{"username":"genericpublisher","media":{"data":[]}}}"""));

            bool second = query.Contains($".after({CursorA})", StringComparison.Ordinal);

            if (second && HasEmptySecondPage)
                return Task.FromResult(Response("""{"business_discovery":{"username":"genericpublisher","media":{"data":[]}}}"""));

            bool secondRecord = second && !ShouldRepeatFirstRecord;
            string id = secondRecord ? "222" : "111";
            var media = new
            {
                id, caption = secondRecord ? "Fixture publisher note two." : FirstCaption,
                timestamp = "2026-11-16T12:00:00+0000", media_type = "IMAGE",
                permalink = "https://www.instagram.com/p/" + (secondRecord ? "FixtureTwo" : "FixtureOne") + "/",
                media_url = $"https://images.cdninstagram.com/{id}.jpg?signature={MediaSignature}",
            };
            object[] records = !second && HasOnlyMalformedFirstPage ? [new { id = "999" }]
                : !second && ShouldIncludeMalformedFirstRecord ? [new { id = "999" }, media] : [media];
            string body = JsonSerializer.Serialize(new
            {
                business_discovery = new
                {
                    username = "genericpublisher",
                    media = new
                    {
                        data = records,
                        paging = new { cursors = new { after = second ? CursorB : CursorA } },
                    },
                },
            });
            return Task.FromResult(Response(body));
        }

        private HttpResponseMessage Response(string body, HttpStatusCode status = HttpStatusCode.OK)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
            if (AppUsage is not null)
                response.Headers.TryAddWithoutValidation("X-App-Usage", AppUsage);

            return response;
        }
    }
}
