using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Sources;

namespace Scfd.Tests.Conformance.Sources;

/// <summary>Runs the Sources reads over the PostgreSQL module.</summary>
public sealed class ModuleSourceOverviewConformanceTests : SourceOverviewBrokerConformance, IClassFixture<SourceModuleFixture>, IDisposable
{
    private readonly SourceModuleFixture fixture;
    private readonly AsyncServiceScope scope;

    public ModuleSourceOverviewConformanceTests(SourceModuleFixture fixture)
    {
        this.fixture = fixture;
        scope = fixture.Services.CreateAsyncScope();
    }

    protected override IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    protected override IRunBroker Runs => scope.ServiceProvider.GetRequiredService<IRunBroker>();
    protected override IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    protected override ISourceOverviewBroker Overview => scope.ServiceProvider.GetRequiredService<ISourceOverviewBroker>();
    protected override TimeProvider Clock => fixture.Clock;
    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed) => ProcessedAnswerSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    protected override Task<bool> PauseHostAsync(SourceModel source, DateTimeOffset until) =>
        HostPause.WriteAsync(fixture.ConnectionString, source.Handle, until);
    protected override Task<bool> FinishRunAsync(RunModel run, RunStatus status, DateTimeOffset at) =>
        RunFinish.WriteAsync(fixture.ConnectionString, run.Id, status, at);
    protected override Task<bool> RefuseRunAsync(RunModel run, FetchOutcome outcome, DateTimeOffset at) =>
        RunFinish.RefuseAsync(fixture.ConnectionString, run.Id, outcome, at);
    protected override Task<bool> FailHostAsync(SourceModel source, int failures) =>
        HostPause.FailAsync(fixture.ConnectionString, source.Handle, failures);
    protected override Task<bool> SetNextDueAsync(PipelineModel pipeline, WorkKind kind, DateTimeOffset due) =>
        ScheduleDue.WriteAsync(fixture.ConnectionString, pipeline.Id, kind, due);
    protected override Task<bool> SeedDetailsBacklogAsync(PipelineModel pipeline, int pending, int failed) =>
        DetailsBacklog.WriteAsync(fixture.ConnectionString, pipeline, pending, failed);
    public void Dispose() => scope.Dispose();
}

/// <summary>Runs the same reads through the HTTP client against the service's routes.</summary>
public sealed class ClientSourceOverviewConformanceTests(SourceClientFixture fixture) : SourceOverviewBrokerConformance, IClassFixture<SourceClientFixture>
{
    protected override IRegistrationBroker Registry => fixture.Services.GetRequiredService<IRegistrationBroker>();
    protected override IRunBroker Runs => fixture.Services.GetRequiredService<IRunBroker>();
    protected override IPostBroker Posts => fixture.Services.GetRequiredService<IPostBroker>();
    protected override IDeliveryBroker Delivery => fixture.Services.GetRequiredService<IDeliveryBroker>();
    protected override ISourceOverviewBroker Overview => fixture.Services.GetRequiredService<ISourceOverviewBroker>();
    protected override TimeProvider Clock => fixture.Clock;
    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed) => ProcessedAnswerSeedWriter.WriteAsync(fixture.ConnectionString, seed);
    protected override Task<bool> PauseHostAsync(SourceModel source, DateTimeOffset until) =>
        HostPause.WriteAsync(fixture.ConnectionString, source.Handle, until);
    protected override Task<bool> FinishRunAsync(RunModel run, RunStatus status, DateTimeOffset at) =>
        RunFinish.WriteAsync(fixture.ConnectionString, run.Id, status, at);
    protected override Task<bool> RefuseRunAsync(RunModel run, FetchOutcome outcome, DateTimeOffset at) =>
        RunFinish.RefuseAsync(fixture.ConnectionString, run.Id, outcome, at);
    protected override Task<bool> FailHostAsync(SourceModel source, int failures) =>
        HostPause.FailAsync(fixture.ConnectionString, source.Handle, failures);
    protected override Task<bool> SetNextDueAsync(PipelineModel pipeline, WorkKind kind, DateTimeOffset due) =>
        ScheduleDue.WriteAsync(fixture.ConnectionString, pipeline.Id, kind, due);
    protected override Task<bool> SeedDetailsBacklogAsync(PipelineModel pipeline, int pending, int failed) =>
        DetailsBacklog.WriteAsync(fixture.ConnectionString, pipeline, pending, failed);
}

/// <summary>Runs the same reads over the test kit's fakes.</summary>
public sealed class FakeSourceOverviewConformanceTests : SourceOverviewBrokerConformance
{
    private readonly FakeRegistrationBroker registry = new(TimeProvider.System);
    private readonly FakeRunBroker runs;
    private readonly FakePostBroker posts;
    private readonly FakeDeliveryBroker delivery;
    private readonly FakeSourceOverviewBroker overview;

    public FakeSourceOverviewConformanceTests()
    {
        runs = new FakeRunBroker(registry);
        posts = new FakePostBroker(registry);
        delivery = new FakeDeliveryBroker(posts, registry);
        overview = new FakeSourceOverviewBroker(registry, runs, posts, delivery);
    }

    protected override IRegistrationBroker Registry => registry;
    protected override IRunBroker Runs => runs;
    protected override IPostBroker Posts => posts;
    protected override IDeliveryBroker Delivery => delivery;
    protected override ISourceOverviewBroker Overview => overview;
    protected override TimeProvider Clock => TimeProvider.System;

    protected override void OnRunStarted(RunModel run, Guid sourceId) => posts.RegisterRun(run.Id, run.ContainerId, sourceId, run.PipelineId);

    protected override Task SeedAnswersAsync(ProcessedAnswerSeed seed)
    {
        overview.SeedAnswers(seed);
        return Task.CompletedTask;
    }

    protected override Task<bool> PauseHostAsync(SourceModel source, DateTimeOffset until)
    {
        overview.SeedHostPause(source.Handle, until);
        return Task.FromResult(true);
    }

    protected override Task<bool> FinishRunAsync(RunModel run, RunStatus status, DateTimeOffset at)
    {
        runs.SeedRuns([run with { Status = status, QueuedAtUtc = at, FinishedAtUtc = at }]);
        return Task.FromResult(true);
    }

    protected override Task<bool> RefuseRunAsync(RunModel run, FetchOutcome outcome, DateTimeOffset at)
    {
        runs.SeedRuns([run with { Status = RunStatus.Failed, FetchOutcome = outcome, QueuedAtUtc = at, FinishedAtUtc = at }]);
        return Task.FromResult(true);
    }

    protected override Task<bool> FailHostAsync(SourceModel source, int failures)
    {
        overview.SeedHostFailures(source.Handle, failures);
        return Task.FromResult(true);
    }

    protected override Task<bool> SetNextDueAsync(PipelineModel pipeline, WorkKind kind, DateTimeOffset due) =>
        Task.FromResult(registry.SetNextDue(pipeline.Id, kind, due) is Result<PipelineModel>.Success);

    protected override Task<bool> SeedDetailsBacklogAsync(PipelineModel pipeline, int pending, int failed)
    {
        overview.SeedPending(pipeline.Id, pending, failed);
        return Task.FromResult(true);
    }
}

/// <summary>Holds a section's discoveries in a PostgreSQL store as discovery and failed details captures leave them: the
/// queued ones, the failed ones (the first parked, as the eighth failure leaves it) and one captured and one gone that no
/// count includes.</summary>
internal static class DetailsBacklog
{
    internal static async Task<bool> WriteAsync(string connectionString, PipelineModel pipeline, int pending, int failed)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            WITH saved AS (
                INSERT INTO scfd.discoveries(id,container_id,source_id,external_key,url,first_seen_at,last_seen_at,detail_state,next_detail_at)
                SELECT gen_random_uuid(),@container,@source,'backlog-'||n,'https://example.test/backlog/'||n,now(),now(),
                    CASE WHEN n<=@pending THEN 'pending' WHEN n<=@pending+@failed THEN 'failed' WHEN n=@pending+@failed+1 THEN 'captured' ELSE 'gone' END,
                    CASE WHEN n=@pending+1 AND @failed>0 THEN 'infinity'::timestamptz ELSE now() END
                FROM generate_series(1,@pending+@failed+2) n
                RETURNING id)
            INSERT INTO scfd.discovery_scopes(container_id,pipeline_id,discovery_id,catalog_url,last_seen_at)
            SELECT @container,@pipeline,id,'https://example.test/catalog',now() FROM saved
            """, connection);
        command.Parameters.AddWithValue("container", pipeline.ContainerId);
        command.Parameters.AddWithValue("source", pipeline.SourceId);
        command.Parameters.AddWithValue("pipeline", pipeline.Id);
        command.Parameters.AddWithValue("pending", pending);
        command.Parameters.AddWithValue("failed", failed);
        await command.ExecuteNonQueryAsync();

        return true;
    }
}

/// <summary>Pauses a host in a PostgreSQL store as a refusal leaves it: one failed lane, paused until a moment.</summary>
internal static class HostPause
{
    internal static async Task<bool> WriteAsync(string connectionString, string hostKey, DateTimeOffset until)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.host_state(host_key) VALUES(@host) ON CONFLICT DO NOTHING;
            INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures,last_challenge_kind,paused_until)
            VALUES(@host,'default',1,'CaptchaTurnstile',@until)
            ON CONFLICT (host_key,lane) DO UPDATE SET paused_until=EXCLUDED.paused_until
            """, connection);
        command.Parameters.AddWithValue("host", hostKey);
        command.Parameters.AddWithValue("until", until);
        await command.ExecuteNonQueryAsync();

        return true;
    }

    /// <summary>Records a host's failures in a row, as failed requests leave them.</summary>
    internal static async Task<bool> FailAsync(string connectionString, string hostKey, int failures)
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
    internal static async Task<bool> WriteAsync(string connectionString, Guid pipelineId, WorkKind kind, DateTimeOffset due)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline AND kind=@kind", connection);
        command.Parameters.AddWithValue("due", due);
        command.Parameters.AddWithValue("pipeline", pipelineId);
        command.Parameters.AddWithValue("kind", kind.ToString().ToLowerInvariant());

        return await command.ExecuteNonQueryAsync() == 1;
    }
}

/// <summary>Ends a run in a PostgreSQL store as a worker leaves it: its status, queued, started and finished at one moment.</summary>
internal static class RunFinish
{
    internal static async Task<bool> WriteAsync(string connectionString, Guid runId, RunStatus status, DateTimeOffset at)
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

    /// <summary>Ends a run as a refusal leaves it: failed with the host's answer as its fetch outcome, at one moment.</summary>
    internal static async Task<bool> RefuseAsync(string connectionString, Guid runId, FetchOutcome outcome, DateTimeOffset at)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.runs SET status='failed',fetch_outcome=@outcome,scheduled_for=@at,queued_at=@at,started_at=@at,finished_at=@at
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
