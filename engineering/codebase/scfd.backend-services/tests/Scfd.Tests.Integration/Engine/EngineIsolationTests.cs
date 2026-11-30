using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace Scfd.Tests.Integration.Engine;

/// <summary>One bad row stays one bad row: a schedule that throws, a run that no longer reads, a refused save and an item that
/// keeps losing its lease each fail alone, and the rest of the engine's work goes on.</summary>
public sealed class EngineIsolationTests
{
    private const string StoreMessage = "The fixture store refuses this capture.";

    [Fact]
    public async Task Scheduler_ShouldQueueTheOtherRows_AndMoveTheThrowingRowOn_WhenOneRowThrows()
    {
        await using var host = await EngineHost.StartAsync();
        var broken = await host.RegisterAsync("alpha.uz", schedules: [Every5Minutes()]);
        var healthy = await host.RegisterAsync("bravo.uz", schedules: [Every5Minutes()]);
        // The broken pipeline's run insert fails inside the scheduler's transaction, which aborts it unless the row is isolated.
        await host.ExecuteAsync($"""
            CREATE FUNCTION scfd.fixture_refuse_run() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
              IF NEW.pipeline_id = '{broken.PipelineId}'::uuid THEN RAISE EXCEPTION 'fixture: this pipeline cannot queue'; END IF;
              RETURN NEW;
            END $$;
            CREATE TRIGGER fixture_refuse_run BEFORE INSERT ON scfd.runs FOR EACH ROW EXECUTE FUNCTION scfd.fixture_refuse_run();
            """);
        using var scope = host.Services.CreateScope();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        DateTimeOffset now = host.Clock.GetUtcNow();

        (await engine.QueueDueAsync()).Should().Be(1, "the healthy row queues although the broken row threw");

        (await Runs(host, healthy.PipelineId)).Should().Be(1);
        (await Runs(host, broken.PipelineId)).Should().Be(0, "the broken row's own writes rolled back");
        (await NextDue(host, broken.PipelineId)).Should().Be(now.AddMinutes(5), "the broken row no longer sorts first");
        (await engine.QueueDueAsync()).Should().Be(0, "the broken row waits for its retry instead of failing every tick");

        await host.ExecuteAsync("DROP TRIGGER fixture_refuse_run ON scfd.runs");
        host.Clock.Advance(TimeSpan.FromMinutes(5));

        await engine.QueueDueAsync();

        (await Runs(host, broken.PipelineId)).Should().Be(1, "the broken row is tried again once its retry is due");
    }

    [Fact]
    public async Task Claim_ShouldFailOnlyTheItemOfARunThatNoLongerReads_AndClaimTheNextItem()
    {
        await using var host = await EngineHost.StartAsync();
        var broken = await host.RegisterAsync("alpha.uz");
        var healthy = await host.RegisterAsync("bravo.uz");
        Fixtures(host, "alpha.uz", count: 1);
        Fixtures(host, "bravo.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var brokenRun = EngineHost.Data(await runs.StartAsync(broken.PipelineId));
        var healthyRun = EngineHost.Data(await runs.StartAsync(healthy.PipelineId));
        await host.ExecuteAsync("""UPDATE scfd.runs SET frozen='{"source":42}'::jsonb WHERE id=@run""", ("run", brokenRun.Id));

        (await host.DrainAsync()).Should().Be(2, "the healthy run's listing and detail run; the broken item is failed, not run");

        (await host.ScalarAsync<string>("SELECT state FROM scfd.work_item WHERE run_id=@run", ("run", brokenRun.Id))).Should().Be("failed");
        (await host.ScalarAsync<string>("SELECT last_error FROM scfd.work_item WHERE run_id=@run", ("run", brokenRun.Id)))
            .Should().Be("The run's frozen settings could not be read (JsonException at $.source).");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.runs WHERE id=@run", ("run", brokenRun.Id))).Should().Be("failed");
        EngineHost.Data(await runs.GetAsync(healthyRun.Id)).Status.Should().Be(RunStatus.Completed);
        host.Fetcher.Calls.Should().NotContain(url => url.Contains("alpha.uz", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RefusedSave_ShouldFailTheItemWithTheStoresMessage_AndFinishTheRunWithoutWaitingForTheLease()
    {
        await using var host = await EngineHost.StartAsync(RefuseCaptures);
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 1);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        (await host.DrainAsync()).Should().Be(2);

        const string detail = "SELECT {0} FROM scfd.work_item WHERE run_id=@run AND step='detail'";
        (await host.ScalarAsync<string>(string.Format(detail, "state"), ("run", run.Id))).Should().Be("failed");
        (await host.ScalarAsync<string>(string.Format(detail, "last_error"), ("run", run.Id))).Should().Be(StoreMessage);
        (await host.ScalarAsync<string>(string.Format(detail, "outcome"), ("run", run.Id))).Should().Be("unexpected_content");
        (await host.ScalarAsync<string>(
            "SELECT a.message FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id WHERE w.run_id=@run AND w.step='detail'",
            ("run", run.Id))).Should().Be(StoreMessage, "the audit names the store's refusal, not an expired lease");
        var finished = EngineHost.Data(await runs.GetAsync(run.Id));
        finished.Status.Should().Be(RunStatus.Failed);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(0);
    }

    [Fact]
    public async Task Claim_ShouldFailAnItemAtItsAttemptsCeiling_AndStillClaimOneBelowIt()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        Fixtures(host, "mstar.uz", count: 2);
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));
        (await host.ProcessAsync()).Should().BeTrue(); // The listing admits both details.
        // Both details lost their last lease: the first after its fifth claim, the second after its fourth.
        await host.ExecuteAsync("""
            UPDATE scfd.work_item SET state='running',lease_owner='dead-worker',lease_until=@expired,
              attempts=CASE WHEN target='https://mstar.uz/events/1' THEN @ceiling ELSE @ceiling-1 END
              WHERE run_id=@run AND step='detail';
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at)
              SELECT run_id,id,attempts,@started FROM scfd.work_item WHERE run_id=@run AND step='detail'
            """, ("expired", host.Clock.GetUtcNow().AddSeconds(-1)), ("started", host.Clock.GetUtcNow().AddMinutes(-1)),
            ("ceiling", ScfdEngine.MaxAttemptsPerItem), ("run", run.Id));

        (await host.DrainAsync()).Should().Be(1, "only the item below the ceiling is claimed again");

        const string first = "SELECT {0} FROM scfd.work_item WHERE run_id=@run AND target='https://mstar.uz/events/1'";
        (await host.ScalarAsync<string>(string.Format(first, "state"), ("run", run.Id))).Should().Be("failed");
        (await host.ScalarAsync<int>(string.Format(first, "attempts"), ("run", run.Id))).Should().Be(ScfdEngine.MaxAttemptsPerItem);
        (await host.ScalarAsync<string>(string.Format(first, "last_error"), ("run", run.Id)))
            .Should().Be("The item was claimed 5 times without finishing; it is not claimed again.");
        (await host.ScalarAsync<string>("""
            SELECT a.outcome||': '||a.message FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id
            WHERE w.run_id=@run AND w.target='https://mstar.uz/events/1'
            """, ("run", run.Id))).Should().Be("interrupted: Worker lease expired.");
        (await host.ScalarAsync<string>(
            "SELECT state FROM scfd.work_item WHERE run_id=@run AND target='https://mstar.uz/events/2'", ("run", run.Id))).Should().Be("done");
        host.Fetcher.Calls.Should().NotContain("https://mstar.uz/events/1");
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Partial);
    }

    [Fact]
    public async Task Claim_ShouldNotCountGatedRateLimitResumes_TowardTheAttemptsCeiling()
    {
        var broker = new ScriptedEnumerate(Answer.Requested429, Answer.Gated, Answer.Requested429, Answer.Gated, Answer.Requested429, Answer.Done);
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<IStepBroker>(broker));
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        // Three real 429s and two resumes the cooldown gated: the sixth claim is past five claims, but only three count.
        for (var claim = 1; claim <= 6; claim++)
        {
            (await host.ProcessAsync()).Should().BeTrue($"claim {claim} runs its step");
            host.Clock.Advance(TimeSpan.FromDays(1));
        }

        (await host.ProcessAsync()).Should().BeFalse();
        broker.Calls.Should().Be(6);
        const string item = "SELECT {0} FROM scfd.work_item WHERE run_id=@run";
        (await host.ScalarAsync<string>(string.Format(item, "state"), ("run", run.Id))).Should().Be("done");
        (await host.ScalarAsync<int>(string.Format(item, "attempts"), ("run", run.Id))).Should().Be(6);
        (await host.ScalarAsync<string>("""
            SELECT string_agg(a.outcome||':'||coalesce(a.http_status::text,'-'),',' ORDER BY a.attempt)
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id WHERE w.run_id=@run
            """, ("run", run.Id))).Should().Be("rate_limited:429,rate_limited:-,rate_limited:429,rate_limited:-,rate_limited:429,ok:-");
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Completed);
    }

    [Fact]
    public async Task Claim_ShouldStillFailAnItem_AfterFiveClaimsThatRequestedOrFailed()
    {
        var broker = new ScriptedEnumerate(Answer.Requested429, Answer.Requested429, Answer.Requested429, Answer.Done);
        await using var host = await EngineHost.StartAsync(services => services.AddSingleton<IStepBroker>(broker));
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var run = EngineHost.Data(await runs.StartAsync(registration.PipelineId));

        // Three real 429s with a lost lease between each: five claims that made a request or failed.
        foreach (var lost in new[] { false, true, false, true, false })
        {
            if (lost)
                (await engine.ClaimAsync(ScfdEngine.ClaimPool.Shared, CancellationToken.None)).Should().NotBeNull("the claim's worker dies");
            else
                (await host.ProcessAsync()).Should().BeTrue();
            host.Clock.Advance(TimeSpan.FromDays(1));
        }

        (await host.ProcessAsync()).Should().BeFalse("the sixth claim fails the item instead of running it");
        broker.Calls.Should().Be(3);
        const string item = "SELECT {0} FROM scfd.work_item WHERE run_id=@run";
        (await host.ScalarAsync<string>(string.Format(item, "state"), ("run", run.Id))).Should().Be("failed");
        (await host.ScalarAsync<string>(string.Format(item, "last_error"), ("run", run.Id)))
            .Should().Be("The item was claimed 5 times without finishing; it is not claimed again.");
        (await host.ScalarAsync<string>("""
            SELECT string_agg(a.outcome||':'||coalesce(a.http_status::text,'-'),',' ORDER BY a.attempt)
            FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id=a.work_item_id WHERE w.run_id=@run
            """, ("run", run.Id))).Should().Be("rate_limited:429,interrupted:-,rate_limited:429,interrupted:-,rate_limited:429");
        EngineHost.Data(await runs.GetAsync(run.Id)).Status.Should().Be(RunStatus.Failed);
    }

    private static ScheduleDeclaration Every5Minutes() =>
        new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromMinutes(5) };

    private static Task<long> Runs(EngineHost host, Guid pipelineId) =>
        host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE pipeline_id=@pipeline", ("pipeline", pipelineId));

    private static Task<DateTimeOffset> NextDue(EngineHost host, Guid pipelineId) =>
        host.ScalarAsync<DateTimeOffset>("SELECT next_due_at FROM scfd.schedules WHERE pipeline_id=@pipeline", ("pipeline", pipelineId));

    private static void Fixtures(EngineHost host, string site, int count)
    {
        host.Fetcher.Set($"https://{site}/sitemap.xml", "<urlset>" + string.Concat(Enumerable.Range(1, count)
            .Select(index => $"<url><loc>https://{site}/events/{index}</loc></url>")) + "</urlset>", "application/xml");
        for (var index = 1; index <= count; index++)
            host.Fetcher.Set($"https://{site}/events/{index}", $$"""
                <html lang="en"><script type="application/ld+json">{"@type":"Event","@id":"#event",
                "name":"The fixture {{index}}","description":"An event with music.","startDate":"2026-11-0{{index}}T19:00:00+05:00"}</script></html>
                """);
    }

    /// <summary>Wraps the module's post store so that it refuses every capture with <see cref="StoreMessage"/>.</summary>
    private static void RefuseCaptures(IServiceCollection services)
    {
        ServiceDescriptor inner = services.Last(descriptor => descriptor.ServiceType == typeof(IPostBroker));
        services.Remove(inner);
        services.AddScoped<IPostBroker>(provider =>
            new RefusingPostBroker((IPostBroker)ActivatorUtilities.CreateInstance(provider, inner.ImplementationType!)));
    }

    private enum Answer { Requested429, Gated, Done }

    /// <summary>Plays the generic site adapter's enumerate step as a capture that resumes after a rate limit: each claim
    /// takes the next answer. A real 429 sends a request and reports its status; a gated answer is the host cooldown
    /// refusing before any request, as the request gate reports it.</summary>
    private sealed class ScriptedEnumerate(params Answer[] script) : IStepBroker
    {
        private int next;

        internal int Calls => next;

        public string AdapterKey => "generic-site";

        public string StepKey => "enumerate";

        public bool ResumeAfterRateLimit => true;

        public Task<StepResult> ExecuteAsync(StepItem item, IStepContext context, CancellationToken cancellationToken = default)
        {
            var answer = script[next++];
            if (answer == Answer.Requested429)
                context.Observe(new StepSignal { Outcome = FetchOutcome.RateLimited, HttpStatus = 429, RetryAfter = TimeSpan.FromMinutes(1) });

            return Task.FromResult(answer switch
            {
                Answer.Requested429 => new StepResult
                {
                    Outcome = FetchOutcome.RateLimited, RetryAfter = TimeSpan.FromMinutes(1), Usage = new() { Requests = 1 },
                },
                Answer.Gated => new StepResult
                {
                    Outcome = FetchOutcome.RateLimited, RetryAfter = TimeSpan.FromMinutes(1), Message = "The host's cooldown holds the request.",
                },
                _ => new StepResult { Outcome = FetchOutcome.Ok, Usage = new() { Requests = 1 } },
            });
        }
    }

    private sealed class RefusingPostBroker(IPostBroker inner) : IPostBroker
    {
        public Task<Result<CaptureSaveResult>> SaveCaptureAsync(Guid containerId, Guid sourceId, Guid? runId, Capture capture,
            PostEnvelope envelope, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<CaptureSaveResult>.Fail(AppErrorFactory.Validation(StoreMessage)));

        public Task<Result<PostModel>> ObserveLinkAsync(Guid containerId, Guid sourceId, LinkObservation observation, Guid? runId = null,
            CancellationToken cancellationToken = default) => inner.ObserveLinkAsync(containerId, sourceId, observation, runId, cancellationToken);

        public Task<Result<PostModel>> GetPostAsync(Guid containerId, Guid postId, CancellationToken cancellationToken = default) =>
            inner.GetPostAsync(containerId, postId, cancellationToken);

        public Task<Result<IReadOnlyList<PostModel>>> ListPostsAsync(Guid containerId, int limit = 100,
            CancellationToken cancellationToken = default) => inner.ListPostsAsync(containerId, limit, cancellationToken);

        public Task<Result<PostMergeModel>> MergeAsync(Guid containerId, Guid survivorId, Guid loserId,
            CancellationToken cancellationToken = default) => inner.MergeAsync(containerId, survivorId, loserId, cancellationToken);

        public Task<Result<PostMergeModel>> UnmergeAsync(Guid containerId, Guid mergeId, CancellationToken cancellationToken = default) =>
            inner.UnmergeAsync(containerId, mergeId, cancellationToken);
    }
}
