using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoD.Sdk.Beta.Be.Scfd.Testing.Sources;

namespace Scfd.Tests.Conformance.Sources;

/// <summary>Runs the Sources reads over the PostgreSQL module.</summary>
public sealed class ModuleContentSourceOverviewConformanceTests : ContentSourceOverviewBrokerConformance, IClassFixture<ContentSourceModuleFixture>, IDisposable
{
    private readonly ContentSourceModuleFixture fixture;
    private readonly AsyncServiceScope scope;

    public ModuleContentSourceOverviewConformanceTests(ContentSourceModuleFixture fixture)
    {
        this.fixture = fixture;
        scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => ModuleSourceDeclarer.From(scope.ServiceProvider);
    protected override IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    protected override IContentSourceOverviewBroker Overview => scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed) => ProcessedAnswerSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    protected override Task SetAvailableAsync(ContentSourceModel source, bool isAvailable) =>
        HostPackage.SetAsync(fixture.Services, source.Id, isAvailable);
    protected override Task SetContentSourceStatusAsync(ContentSourceModel source, ContentSourceStatus status) =>
        ContentSourceRunControls.SetAsync(fixture.Services, source.Id, status);
    protected override Task<bool> PauseHostAsync(ContentSourceModel source, DateTimeOffset until) =>
        HostPause.WriteAsync(fixture.ConnectionString, source.Url.IdnHost, until);
    protected override Task<bool> FinishRunAsync(
        RunModel run,
        RunStatus status,
        DateTimeOffset at) =>
        RunFinish.WriteAsync(fixture.ConnectionString, run.Id, status, at);
    protected override Task<bool> RefuseRunAsync(
        RunModel run,
        FetchOutcomeType outcome,
        DateTimeOffset at) =>
        RunFinish.RefuseAsync(fixture.ConnectionString, run.Id, outcome, at);
    protected override Task<bool> FailHostAsync(ContentSourceModel source, int failures) =>
        HostPause.FailAsync(fixture.ConnectionString, source.Url.IdnHost, failures);
    protected override Task<bool> SetNextDueAsync(
        PipelineModel pipeline,
        WorkType kind,
        DateTimeOffset due) =>
        ScheduleDue.WriteAsync(fixture.ConnectionString, pipeline.Id, kind, due);
    protected override Task<bool> SeedDetailsBacklogAsync(
        PipelineModel pipeline,
        int pending,
        int failed) =>
        DetailsBacklog.WriteAsync(fixture.ConnectionString, pipeline, pending, failed);
    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same reads through the HTTP client against the service's routes.</summary>
public sealed class ClientContentSourceOverviewConformanceTests(ContentSourceClientFixture fixture) : ContentSourceOverviewBrokerConformance, IClassFixture<ContentSourceClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IContentSourceDeclarer Declarer => fixture.Declarer;
    protected override IRunBroker Runs => fixture.Services.GetRequiredService<IRunBroker>();
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => fixture.Services.GetRequiredService<IDeliveryBroker>();
    protected override IContentSourceOverviewBroker Overview => fixture.Services.GetRequiredService<IContentSourceOverviewBroker>();
    protected override IUtcClock Clock => new UtcClock(fixture.Clock);
    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed) => ProcessedAnswerSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    protected override Task SetAvailableAsync(ContentSourceModel source, bool isAvailable) =>
        HostPackage.SetAsync(fixture.HostServices, source.Id, isAvailable);
    protected override Task SetContentSourceStatusAsync(ContentSourceModel source, ContentSourceStatus status) =>
        ContentSourceRunControls.SetAsync(fixture.HostServices, source.Id, status);
    protected override Task<bool> PauseHostAsync(ContentSourceModel source, DateTimeOffset until) =>
        HostPause.WriteAsync(fixture.ConnectionString, source.Url.IdnHost, until);
    protected override Task<bool> FinishRunAsync(
        RunModel run,
        RunStatus status,
        DateTimeOffset at) =>
        RunFinish.WriteAsync(fixture.ConnectionString, run.Id, status, at);
    protected override Task<bool> RefuseRunAsync(
        RunModel run,
        FetchOutcomeType outcome,
        DateTimeOffset at) =>
        RunFinish.RefuseAsync(fixture.ConnectionString, run.Id, outcome, at);
    protected override Task<bool> FailHostAsync(ContentSourceModel source, int failures) =>
        HostPause.FailAsync(fixture.ConnectionString, source.Url.IdnHost, failures);
    protected override Task<bool> SetNextDueAsync(
        PipelineModel pipeline,
        WorkType kind,
        DateTimeOffset due) =>
        ScheduleDue.WriteAsync(fixture.ConnectionString, pipeline.Id, kind, due);
    protected override Task<bool> SeedDetailsBacklogAsync(
        PipelineModel pipeline,
        int pending,
        int failed) =>
        DetailsBacklog.WriteAsync(fixture.ConnectionString, pipeline, pending, failed);
}

/// <summary>Runs the same reads over the test kit's fakes.</summary>
public sealed class FakeContentSourceOverviewConformanceTests : ContentSourceOverviewBrokerConformance
{
    private readonly FakeRegistrationBroker registry = new(SystemUtcClock.Instance)
    {
        SectionCatalog = new GenericSourceAdapter(ContentSourceReadMethod.Sitemap),
    };
    private readonly FakeRunBroker runs;
    private readonly FakePostBroker posts;
    private readonly FakeDeliveryBroker delivery;
    private readonly FakeContentSourceOverviewBroker overview;

    public FakeContentSourceOverviewConformanceTests()
    {
        runs = new FakeRunBroker(registry, SystemUtcClock.Instance);
        posts = new FakePostBroker(registry, SystemUtcClock.Instance);
        delivery = new FakeDeliveryBroker(posts, registry, SystemUtcClock.Instance);
        overview = new FakeContentSourceOverviewBroker(registry, runs, posts, delivery, SystemUtcClock.Instance);
    }

    protected override IRegistrationBroker Registry => registry;
    protected override IContentSourceDeclarer Declarer => registry;
    protected override IRunBroker Runs => runs;
    protected override IPostBroker Posts => posts;
    protected override IDeliveryBroker Delivery => delivery;
    protected override IContentSourceOverviewBroker Overview => overview;
    protected override IUtcClock Clock => SystemUtcClock.Instance;

    protected override void OnRunStarted(RunModel run, Guid contentSourceId) => posts.RegisterRun(run.Id, contentSourceId, run.PipelineId);

    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed)
    {
        overview.SeedAnswers(seed);
        return Task.CompletedTask;
    }

    protected override Task SetAvailableAsync(ContentSourceModel source, bool isAvailable)
    {
        overview.SeedAvailability(source.Id, isAvailable);
        return Task.CompletedTask;
    }

    protected override Task SetContentSourceStatusAsync(ContentSourceModel source, ContentSourceStatus status)
    {
        registry.SeedContentSource(source with { Status = status });
        return Task.CompletedTask;
    }

    protected override Task<bool> PauseHostAsync(ContentSourceModel source, DateTimeOffset until)
    {
        overview.SeedHostPause(source.Url.IdnHost, until);
        return Task.FromResult(true);
    }

    protected override Task<bool> FinishRunAsync(
        RunModel run,
        RunStatus status,
        DateTimeOffset at)
    {
        runs.SeedRuns([run with { Status = status, QueuedAtUtc = at, FinishedAtUtc = at }]);
        return Task.FromResult(true);
    }

    protected override Task<bool> RefuseRunAsync(
        RunModel run,
        FetchOutcomeType outcome,
        DateTimeOffset at)
    {
        runs.SeedRuns([run with { Status = RunStatus.Failed, FetchOutcomeType = outcome, QueuedAtUtc = at, FinishedAtUtc = at }]);
        return Task.FromResult(true);
    }

    protected override Task<bool> FailHostAsync(ContentSourceModel source, int failures)
    {
        overview.SeedHostFailures(source.Url.IdnHost, failures);
        return Task.FromResult(true);
    }

    protected override Task<bool> SetNextDueAsync(
        PipelineModel pipeline,
        WorkType kind,
        DateTimeOffset due) =>
        Task.FromResult(registry.SetNextDue(pipeline.Id, kind, due) is Result<PipelineModel>.Success);

    protected override Task<bool> SeedDetailsBacklogAsync(
        PipelineModel pipeline,
        int pending,
        int failed)
    {
        overview.SeedPending(pipeline.Id, pending, failed);
        return Task.FromResult(true);
    }
}

/// <summary>Loads or unloads a source's package on a module host, as its package sync would.</summary>
internal static class HostPackage
{
    internal static Task SetAsync(
        IServiceProvider host,
        Guid contentSourceId,
        bool isAvailable)
    {
        if (isAvailable)
        {
            host.MakeContentSourceEligible(contentSourceId);
        }
        else
        {
            var eligible = host.GetRequiredService<EligibleContentSources>();
            eligible.Publish([.. eligible.Ids.Where(id => id != contentSourceId)]);
        }

        return Task.CompletedTask;
    }
}

/// <summary>Seeds a section's discoveries into a PostgreSQL store as the captures leave them.</summary>
internal static class DetailsBacklog
{
    internal static async Task<bool> WriteAsync(
        string connectionString,
        PipelineModel pipeline,
        int pending,
        int failed)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            WITH saved AS (
                INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,first_seen_at,last_seen_at,detail_state,next_detail_at)
                SELECT gen_random_uuid(),@source,'backlog-'||n,'https://example.test/backlog/'||n,now(),now(),
                    CASE WHEN n<=@pending THEN 'pending' WHEN n<=@pending+@failed THEN 'failed' WHEN n=@pending+@failed+1 THEN 'captured' ELSE 'gone' END,
                    CASE WHEN n=@pending+1 AND @failed>0 THEN 'infinity'::timestamptz ELSE now() END
                FROM generate_series(1,@pending+@failed+2) n
                RETURNING id)
            INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,first_seen_at,last_seen_at)
            SELECT @pipeline,id,'https://example.test/catalog',now(),now() FROM saved
            """, connection);
        command.Parameters.AddWithValue("source", pipeline.ContentSourceId);
        command.Parameters.AddWithValue("pipeline", pipeline.Id);
        command.Parameters.AddWithValue("pending", pending);
        command.Parameters.AddWithValue("failed", failed);
        await command.ExecuteNonQueryAsync();

        return true;
    }
}

/// <summary>Pauses a host in a PostgreSQL store as a refusal leaves it: a failed lane, paused until a moment.</summary>
internal static class HostPause
{
    internal static async Task<bool> WriteAsync(
        string connectionString,
        string hostKey,
        DateTimeOffset until)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.host_state(host_key) VALUES(@host) ON CONFLICT DO NOTHING;
            INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures,last_challenge_type,paused_until)
            VALUES(@host,'default',1,'CaptchaTurnstile',@until)
            ON CONFLICT (host_key,lane) DO UPDATE SET paused_until=EXCLUDED.paused_until
            """, connection);
        command.Parameters.AddWithValue("host", hostKey);
        command.Parameters.AddWithValue("until", until);
        await command.ExecuteNonQueryAsync();

        return true;
    }

    /// <summary>Pauses a whole host as a refused fetch does, a challenge as its reason and no lane paused.</summary>
    internal static async Task WriteWholeHostAsync(
        string connectionString,
        string hostKey,
        DateTimeOffset until)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.host_state(host_key,paused_until,pause_reason) VALUES(@host,@until,'challenge')
            ON CONFLICT (host_key) DO UPDATE SET paused_until=EXCLUDED.paused_until,pause_reason=EXCLUDED.pause_reason
            """, connection);
        command.Parameters.AddWithValue("host", hostKey);
        command.Parameters.AddWithValue("until", until);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Records a host's failures in a row, as failed requests leave them.</summary>
    internal static async Task<bool> FailAsync(
        string connectionString,
        string hostKey,
        int failures)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.host_state(host_key,consecutive_failures) VALUES(@host,@failures)
            ON CONFLICT (host_key) DO UPDATE SET consecutive_failures=EXCLUDED.consecutive_failures
            """, connection);
        command.Parameters.AddWithValue("host", hostKey);
        command.Parameters.AddWithValue("failures", failures);
        await command.ExecuteNonQueryAsync();

        return true;
    }
}

/// <summary>Stamps a schedule row's next due time in a PostgreSQL store, as the scheduler leaves it.</summary>
internal static class ScheduleDue
{
    internal static async Task<bool> WriteAsync(
        string connectionString,
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset due)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline AND type=@kind", connection);
        command.Parameters.AddWithValue("due", due);
        command.Parameters.AddWithValue("pipeline", pipelineId);
        command.Parameters.AddWithValue("kind", SnakeCaseEnum<WorkType>.ToText(kind));

        return await command.ExecuteNonQueryAsync() == 1;
    }
}

/// <summary>Ends a run in a PostgreSQL store as a worker leaves it, with status and times at one moment.</summary>
internal static class RunFinish
{
    internal static async Task<bool> WriteAsync(
        string connectionString,
        Guid runId,
        RunStatus status,
        DateTimeOffset at)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.runs SET status=@status,scheduled_for=@at,queued_at=@at,started_at=@at,finished_at=@at WHERE id=@id
            """, connection);
        command.Parameters.AddWithValue("status", status.ToString().ToLowerInvariant());
        command.Parameters.AddWithValue("at", at);
        command.Parameters.AddWithValue("id", runId);
        await command.ExecuteNonQueryAsync();

        return true;
    }

    /// <summary>Ends a run as a refusal leaves it: failed, with the host's answer as its fetch outcome.</summary>
    internal static async Task<bool> RefuseAsync(
        string connectionString,
        Guid runId,
        FetchOutcomeType outcome,
        DateTimeOffset at)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.runs SET status='failed',fetch_outcome_type=@outcome,scheduled_for=@at,queued_at=@at,started_at=@at,finished_at=@at
            WHERE id=@id
            """, connection);
        command.Parameters.AddWithValue("outcome", string.Concat(outcome.ToString().Select((letter, index) =>
            index > 0 && char.IsUpper(letter) ? "_" + char.ToLowerInvariant(letter) : char.ToLowerInvariant(letter).ToString())));
        command.Parameters.AddWithValue("at", at);
        command.Parameters.AddWithValue("id", runId);
        await command.ExecuteNonQueryAsync();

        return true;
    }
}
