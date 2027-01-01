using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Engine;

/// <summary>What the engine does with data PostgreSQL rejects, and what its logs may say about a failure.</summary>
public sealed class StoreRejectionTests
{
    private const string Entry = "https://mstar.uz/sitemap.xml";
    private const string First = "https://mstar.uz/events/1";
    private const string Second = "https://mstar.uz/events/2";
    private const string PostText = "Call the organizer on +998901234567";

    [Fact]
    public async Task Page_ShouldBeSavedOnce_WhenItsTextHoldsANulCharacter()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        // The title, the text and a nested field hold U+0000; the text also spells its escape as plain characters.
        host.Fetcher.Set(First, """
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event","name":"The\u0000 fixture",
            "description":"An event\u0000 with \\u0000 music.","startDate":"2026-11-01T19:00:00+05:00","location":{"@type":"Place","name":"Old\u0000 town"}}</script></html>
            """);

        var run = await RunAsync(host, pipeline, WorkType.Capture);

        run.Status.Should().Be(RunStatus.Completed);
        run.Captured.Should().Be(1);
        (await host.ScalarAsync<string>("SELECT base->>'title' FROM scfd.posts")).Should().Be("The fixture");
        (await host.ScalarAsync<string>("SELECT base->>'text' FROM scfd.posts")).Should().Be(@"An event with \u0000 music.");
        host.Fetcher.Calls.Count(url => url == First).Should().Be(1);

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await RunAsync(host, pipeline, WorkType.Capture)).Unchanged.Should().Be(1, "the same page reads as the same post");
    }

    [Fact]
    public async Task Listing_ShouldBeSaved_WhenItsTextHoldsANulCharacter()
    {
        await using var host = await EngineHost.StartAsync(services => services.ReplaceStepBrokers(_ => new NulCatalog()));
        var pipeline = (await host.RegisterAsync()).PipelineId;

        var run = await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        run.Status.Should().Be(RunStatus.Completed);
        run.Discovered.Should().Be(1);
        (await host.ScalarAsync<string>("SELECT external_key||'|'||title||'|'||(native_fields->>'price') FROM scfd.discoveries"))
            .Should().Be("event-1|The fixture|10");
        (await host.ScalarAsync<string>("SELECT payload->>'cursor' FROM scfd.catalog_pages WHERE payload IS NOT NULL")).Should().Be("page-2");
        (await host.ScalarAsync<string>("SELECT last_error FROM scfd.work_item WHERE payload IS NOT NULL")).Should().Be("The last page.");
    }

    [Fact]
    public async Task Observation_ShouldFindItsLink_WhenTheKeyHoldsANulCharacter()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "event-1", PostText) with { ExternalKey = "event\u0000-1" };
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, PostStoreTests.Envelope("The fixture", PostText))).ValueOrThrow();

        var post = (await host.Posts.ObserveLinkAsync(host.ContentSourceId,
            new() { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 })).ValueOrThrow();

        post.Links.Single().CheckCount.Should().Be(1);
    }

    [Fact]
    public async Task ProcessingResult_ShouldBeSaved_WhenItHoldsANulCharacter()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddKeyedSingleton<ICaptureProcessor>("fixture@1",
            new ScriptedProcessor(() => new(new StepResult { OutcomeType = FetchOutcomeType.Ok }, JsonSerializer.SerializeToElement(new { summary = "A\u0000 night" })))));
        var pipeline = (await host.RegisterAsync(schedules: [FixtureProcessing()])).PipelineId;
        host.Fetcher.Set(Entry, Listing(First), "application/xml");
        host.Fetcher.Set(First, Event(1));
        await RunAsync(host, pipeline, WorkType.Capture);

        await RunAsync(host, pipeline, WorkType.PostContentProcessing);

        (await host.ScalarAsync<string>("SELECT result->>'summary' FROM scfd.processing_results")).Should().Be("A night");
    }

    [Theory]
    [InlineData("22P05")]
    [InlineData("23514")]
    public async Task Detail_ShouldFailOnceAndBackOff_WhenPostgresRejectsItsData(string state)
    {
        var logs = new CapturedLogs();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILoggerProvider>(logs));
        var pipeline = (await host.RegisterAsync()).PipelineId;
        await DiscoverAsync(host, pipeline, First, Second);
        await RefuseCapturesAsync(host, state);

        var run = await RunAsync(host, pipeline, WorkType.PostFollowUpCapture);

        run.Status.Should().Be(RunStatus.Partial, "the other detail is saved without waiting out a lease");
        run.Captured.Should().Be(1);
        run.Failed.Should().Be(1);
        host.Fetcher.Calls.Count(url => url == First).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT last_error FROM scfd.work_item WHERE state='failed'"))
            .Should().Be($"The store rejected the data (PostgresException {state}).");
        (await SaveOperationAsync(host, First))
            .Should().Be($"failed The store rejected the data (PostgresException {state}). Refused 1: {First} (PostgresException {state}).");
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries WHERE url=@url", ("url", First))).Should().Be("failed");
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries WHERE url=@url", ("url", First))).Should().Be(1);
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_detail_at FROM scfd.discoveries WHERE url=@url", ("url", First)))
            .Should().Be(host.Clock.GetUtcNow() + PostgresDiscoveryRepository.FirstDetailRetry);
        logs.Text.Should().Contain(state).And.NotContain(PostText);
    }

    [Theory]
    [InlineData(null, "'External Key' must not be empty.", "Validation")]
    [InlineData("23514", "The store rejected the data (PostgresException 23514).", "PostgresException 23514")]
    // A limit of the store that is not the key's: this key is short.
    [InlineData("54000", "The store rejected the data (PostgresException 54000).", "PostgresException 54000")]
    public async Task Page_ShouldKeepItsOtherCaptures_WhenTheStoreRefusesTheMiddleOne(
        string? state,
        string message,
        string kind)
    {
        await using var host = await EngineHost.StartAsync(services =>
            services.ReplaceStepBrokers(_ => new ThreeEvents(isMiddleUnnamed: state is null)));
        var pipeline = (await host.RegisterAsync()).PipelineId;
        if (state is not null)
            await host.ExecuteAsync($"""
                CREATE FUNCTION scfd.fixture_refuse_link() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  IF NEW.external_key='event-2' THEN RAISE EXCEPTION '{PostText}' USING ERRCODE='{state}'; END IF;
                  RETURN NEW;
                END $$;
                CREATE TRIGGER fixture_refuse_link BEFORE INSERT ON scfd.post_links FOR EACH ROW EXECUTE FUNCTION scfd.fixture_refuse_link();
                """);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, WorkType.Capture));

        await host.ProcessAsync();

        EngineHost.Data(await runs.GetAsync(queued.Id)).Message!.Should().Be(message);
        (await host.ScalarAsync<string>("SELECT state||' '||last_error FROM scfd.work_item WHERE target=@url", ("url", Entry)))
            .Should().Be("done " + message);
        (await SaveOperationAsync(host, Entry)).Should().Be($"completed Refused 1: https://mstar.uz/events/2 ({kind}).", "the trace names the capture");
        await host.DrainAsync();
        var run = EngineHost.Data(await runs.GetAsync(queued.Id));
        (run.Status, run.Captured, run.NewPosts, run.Failed, run.Pages)
            .Should().Be((RunStatus.Partial, 2, 2, 1, 2), "the page named a further one, which the run still read");
        (await host.ScalarAsync<string>("SELECT string_agg(external_key,' ' ORDER BY external_key) FROM scfd.post_links")).Should().Be("event-1 event-3");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(2, "the refused capture left no post behind");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.link_check_log")).Should().Be(2, "the page's other sightings are kept");
    }

    [Fact]
    public async Task Detail_ShouldKeepItsLease_WhenTheStoreFailsForAnotherReason()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        await DiscoverAsync(host, pipeline, First);
        await RefuseCapturesAsync(host, "53100");
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.PostFollowUpCapture));

        await host.Invoking(engine => engine.ProcessAsync()).Should().ThrowAsync<PostgresException>();

        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(0, "a full disk says nothing about the ad");
        await host.ExecuteAsync("DROP TRIGGER fixture_refuse_capture ON scfd.captures");
        host.Clock.Advance(TimeSpan.FromSeconds(31));
        await host.DrainAsync();
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("captured");
    }

    [Fact]
    public async Task UnrunnableDetail_ShouldCountOneFailedAttemptAndReleaseItsDiscovery()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        await DiscoverAsync(host, pipeline, First);
        using var scope = host.Services.CreateScope();
        EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.PostFollowUpCapture));
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        for (int claim = 0; claim < ScfdEngine.MaxAttemptsPerItem; claim++)
        {
            (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull("the claim's worker dies");
            host.Clock.Advance(TimeSpan.FromSeconds(31));
        }

        (await host.ProcessAsync()).Should().BeFalse();

        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("failed");
        (await host.ScalarAsync<int>("SELECT detail_attempts FROM scfd.discoveries")).Should().Be(1);
        (await host.ScalarAsync<bool>("SELECT reserved_run_id IS NULL FROM scfd.discoveries")).Should().BeTrue();
        (await host.ScalarAsync<DateTimeOffset>("SELECT next_detail_at FROM scfd.discoveries"))
            .Should().Be(host.Clock.GetUtcNow() + PostgresDiscoveryRepository.FirstDetailRetry);
    }

    [Fact]
    public async Task UnrunnablePreviewPage_ShouldNotHoldTheCatalogsCursor()
    {
        await using var host = await EngineHost.StartAsync();
        var pipeline = (await host.RegisterAsync()).PipelineId;
        host.Fetcher.Set(Entry, "<sitemapindex><sitemap><loc>https://mstar.uz/next.xml</loc></sitemap></sitemapindex>", "application/xml");
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        EngineHost.Data(await runs.StartAsync(pipeline, WorkType.PostPreviewCapture));
        (await host.ProcessAsync()).Should().BeTrue();
        await host.ExecuteAsync("UPDATE scfd.work_item SET attempts=@ceiling WHERE state='queued'", ("ceiling", ScfdEngine.MaxAttemptsPerItem));
        (await host.ProcessAsync()).Should().BeFalse();
        host.Fetcher.Calls.Clear();
        host.Fetcher.Set(Entry, "<urlset></urlset>", "application/xml");
        host.Clock.Advance(TimeSpan.FromHours(1));

        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);

        host.Fetcher.Calls.Should().Equal(Entry);
    }

    [Fact]
    public async Task Worker_ShouldLogTheFailureWithoutItsText_WhenTheStoreFails()
    {
        var logs = new CapturedLogs();
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<ILoggerProvider>(logs));
        var pipeline = (await host.RegisterAsync()).PipelineId;
        await DiscoverAsync(host, pipeline, First);
        await RefuseCapturesAsync(host, "53100");
        using (var scope = host.Services.CreateScope())
            EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline, WorkType.PostFollowUpCapture));
        using var worker = new ScfdWorker(host.Services.GetRequiredService<IServiceScopeFactory>(), Options.Create(new ScfdEngineOptions()),
            new UtcClock(host.Clock), host.Clock, host.Services.GetRequiredService<ILogger<ScfdWorker>>());

        await worker.StartAsync(CancellationToken.None);
        for (int check = 0; check < 400 && !logs.Text.Contains("queue tick failed", StringComparison.Ordinal); check++)
            await Task.Delay(25);
        await worker.StopAsync(CancellationToken.None);

        logs.Text.Should().Contain("queue tick failed").And.Contain("PostgresException 53100").And.NotContain(PostText);
    }

    [Fact]
    public async Task FailedStep_ShouldLogTheExceptionsTypeOnly()
    {
        var logs = new CapturedLogs();
        var events = new FakeLoggerProvider();
        await using var host = await EngineHost.StartAsync(services =>
        {
            services.AddSingleton<ILoggerProvider>(logs);
            services.AddSingleton<ILoggerProvider>(events);
            services.AddKeyedSingleton<ICaptureProcessor>("fixture@1", new ScriptedProcessor(() => throw new InvalidOperationException(PostText)));
        });
        var pipeline = (await host.RegisterAsync(schedules: [FixtureProcessing()])).PipelineId;
        host.Fetcher.Set(Entry, Listing(First, Second), "application/xml");
        host.Fetcher.Set(First, Event(1));
        host.Fetcher.Set(Second, (_, _) => throw new InvalidOperationException(PostText));

        await RunAsync(host, pipeline, WorkType.Capture);
        await RunAsync(host, pipeline, WorkType.PostContentProcessing);

        logs.Text.Should().Contain("SCFD step detail failed").And.Contain("Saved capture processing failed")
            .And.Contain(nameof(InvalidOperationException)).And.NotContain(PostText);
        var failures = events.Collector.GetSnapshot().Where(record => record.Id.Id is 1014 or 1015).ToList();
        failures.Should().HaveCount(2, "one failed step and one failed processing each take one line")
            .And.OnlyContain(record => record.Level == LogLevel.Error);
        failures.Should().OnlyContain(record => record.Scopes.OfType<IReadOnlyDictionary<string, object?>>()
            .Any(scope => scope.ContainsKey("RunId") && scope.ContainsKey("WorkItemId")), "a claim runs inside its scope");
    }

    /// <summary>Makes the store reject the first event's capture, with a message that quotes the post.</summary>
    private static Task RefuseCapturesAsync(EngineHost host, string state)
    {
        return host.ExecuteAsync($"""
            CREATE FUNCTION scfd.fixture_refuse_capture() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              IF NEW.request_url='{First}' THEN RAISE EXCEPTION '{PostText}' USING ERRCODE='{state}'; END IF;
              RETURN NEW;
            END $$;
            CREATE TRIGGER fixture_refuse_capture BEFORE INSERT ON scfd.captures FOR EACH ROW EXECUTE FUNCTION scfd.fixture_refuse_capture();
            """);
    }

    /// <summary>Reads how the save of a page's captures ended in its run's trace, and what it says.</summary>
    private static Task<string> SaveOperationAsync(EngineHost host, string url)
    {
        return host.ScalarAsync<string>("""
            SELECT (o->'result'->>'status')||' '||(o->'result'->>'message') FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id,
              jsonb_array_elements(a.operations) o WHERE w.target=@url AND o->>'key'='save-capture'
            """, ("url", url));
    }

    private static async Task DiscoverAsync(
        EngineHost host,
        Guid pipeline,
        params string[] urls)
    {
        host.Fetcher.Set(Entry, Listing(urls), "application/xml");
        for (int index = 0; index < urls.Length; index++)
            host.Fetcher.Set(urls[index], Event(index + 1));
        await RunAsync(host, pipeline, WorkType.PostPreviewCapture);
        // The first page is the first one due.
        await host.ExecuteAsync("UPDATE scfd.discoveries SET next_detail_at=next_detail_at-interval '1 second' WHERE url=@url", ("url", First));
    }

    private static string Listing(params string[] urls)
    {
        return "<urlset>" + string.Concat(urls.Select(url => $"<url><loc>{url}</loc></url>")) + "</urlset>";
    }

    private static string Event(int index)
    {
        return
            $$"""
            <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
            "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
            """;
    }

    private static async Task<RunModel> RunAsync(
        EngineHost host,
        Guid pipeline,
        WorkType kind)
    {
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, kind));
        await host.DrainAsync();

        return EngineHost.Data(await runs.GetAsync(queued.Id));
    }

    private static ScheduleDeclaration FixtureProcessing()
    {
        return new() { Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 1, Processor = "fixture@1" } };
    }

    /// <summary>Answers every processing call with one script.</summary>
    private sealed class ScriptedProcessor(Func<CaptureProcessResult> answer) : ICaptureProcessor
    {
        public string Key => "fixture@1";

        public bool IsAiRequired => false;

        public Task<CaptureProcessResult> ProcessAsync(CaptureProcessInput input, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(answer());
        }
    }

    /// <summary>Reads three events off the entry page, which names a further page that holds nothing.</summary>
    private sealed class ThreeEvents(bool isMiddleUnnamed) : IStepBroker
    {
        public string AdapterKey => "generic-site";

        public string StepKey => "enumerate";

        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            if (item.Target != Entry)
                return Task.FromResult(new StepResult { OutcomeType = FetchOutcomeType.Ok });

            var captures = Enumerable.Range(1, 3).Select(index => new Capture
            {
                ExternalKey = index == 2 && isMiddleUnnamed ? " " : "event-" + index, Url = "https://mstar.uz/events/" + index,
                RequestUrl = Entry, FinalUrl = Entry, CapturedAtUtc = new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero),
                ContentType = "text/html", HttpStatus = 200, Body = Encoding.UTF8.GetBytes(Event(index)), ContentProjection = "event " + index,
            }).ToList();

            return Task.FromResult(new StepResult
            {
                OutcomeType = FetchOutcomeType.Ok, Captures = captures,
                Links = [.. captures.Select(capture => new LinkObservation
                {
                    ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200,
                    ObservedAtUtc = capture.CapturedAtUtc,
                })],
                Next = [new() { StepKey = "enumerate", Target = Entry + "?page=2" }],
            });
        }
    }

    /// <summary>Lists one event and a second, empty page, with U+0000 in every text it returns.</summary>
    private sealed class NulCatalog : IStepBroker
    {
        public string AdapterKey => "generic-site";

        public string StepKey => "enumerate";

        public Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(item.Payload is not null
                ? new StepResult { OutcomeType = FetchOutcomeType.Ok, Message = "The last\u0000 page." }
                : new StepResult
                {
                    OutcomeType = FetchOutcomeType.Ok,
                    Next =
                    [
                        new()
                        {
                            StepKey = "detail", Target = First,
                            Discovery = new()
                            {
                                Url = First, ExternalKey = "event\u0000-1", Title = "The\u0000 fixture",
                                NativeFields = JsonSerializer.SerializeToElement(new { price = "1\u00000" }),
                            },
                        },
                        new() { StepKey = "enumerate", Target = Entry + "?page=2", Payload = JsonSerializer.SerializeToElement(new { cursor = "page\u0000-2" }) },
                    ],
                });
        }
    }

    /// <summary>Keeps every line the engine logs, with the whole exception a sink would print.</summary>
    private sealed class CapturedLogs : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _lines = [];

        internal string Text => string.Join('\n', _lines);

        public ILogger CreateLogger(string categoryName)
        {
            return new Sink(_lines);
        }

        public void Dispose()
        {
        }

        private sealed class Sink(ConcurrentQueue<string> lines) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull
            {
                return null;
            }

            public bool IsEnabled(LogLevel logLevel)
            {
                return logLevel >= LogLevel.Warning;
            }

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                if (IsEnabled(logLevel))
                    lines.Enqueue(formatter(state, exception) + exception);
            }
        }
    }
}
