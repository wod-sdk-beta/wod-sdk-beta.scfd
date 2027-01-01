using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using Xunit.Abstractions;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Reads the newest runs of many long histories over PostgreSQL: one statement, one index walk each.</summary>
public sealed class RunListTests(ITestOutputHelper output)
{
    private const int Busy = 20;
    private const int RunsEach = 5_000;
    private static readonly DateTimeOffset Newest = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task List_ShouldReadEachPipelinesNewestRuns_ThroughTheKeysetIndex()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var first = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var pipelines = new List<Guid> { first.Id };
        for (int section = 1; section <= Busy; section++)
            pipelines.Add(EngineHost.Data(await registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = first.ContentSourceId,
                Scope = new PipelineScope { Url = $"https://mstar.uz/section-{section}" },
            })).Id);
        Guid[] busy = [.. pipelines.Take(Busy)];
        Guid quiet = pipelines[Busy];

        // Every busy pipeline queued at the same moments, so the run id has ties to break; the quiet one long before.
        await host.ExecuteAsync("""
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,completion_reason_type,finished_at)
            SELECT gen_random_uuid(), p, 'capture', 'schedule', at, at, 'completed', 'exhausted', at + interval '30 seconds'
            FROM unnest(@busy) AS p CROSS JOIN generate_series(0, @last) AS n
            CROSS JOIN LATERAL (SELECT @newest - make_interval(secs => n) AS at) moment;
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,completion_reason_type,finished_at)
            VALUES (gen_random_uuid(), @quiet, 'capture', 'schedule', @old, @old, 'completed', 'exhausted', @old);
            ANALYZE scfd.runs;
            """, ("busy", busy), ("quiet", quiet), ("newest", Newest), ("old", Newest.AddYears(-1)), ("last", RunsEach - 1));

        var all = EngineHost.Data(await runs.GetAllAsync([], RunListConstants.DefaultLimit));

        all.Should().HaveCount(Busy * RunListConstants.DefaultLimit + 1);
        all.GroupBy(run => run.PipelineId).Where(group => group.Key != quiet).Should()
            .OnlyContain(group => group.Count() == RunListConstants.DefaultLimit
                && group.Min(run => run.QueuedAtUtc) == Newest.AddSeconds(1 - RunListConstants.DefaultLimit));
        all[^1].PipelineId.Should().Be(quiet, "its one run is the oldest, and twenty busy pipelines do not crowd it out");
        all.Zip(all.Skip(1)).Should().OnlyContain(pair => pair.First.QueuedAtUtc > pair.Second.QueuedAtUtc
            || pair.First.QueuedAtUtc == pair.Second.QueuedAtUtc && pair.First.Id.CompareTo(pair.Second.Id) > 0);
        EngineHost.Data(await runs.GetAllAsync([quiet, busy[3]], RunListConstants.DefaultLimit)).Select(run => run.PipelineId)
            .Should().Equal([.. Enumerable.Repeat(busy[3], RunListConstants.DefaultLimit), quiet]);

        foreach (var (label, named) in new (string, Guid[])[] { ("every pipeline", []), ("twenty named", busy) })
        {
            var (nodes, milliseconds) = await PlanAsync(host.ConnectionString, named);
            output.WriteLine($"{label}: {milliseconds} ms; {string.Join("; ", nodes)}");
            nodes.Should().Contain(node => node.Relation == "runs" && node.Index == "ix_runs_pipeline_keyset"
                && node.Rows <= RunListConstants.DefaultLimit, label);
            nodes.Should().NotContain(node => node.Relation == "runs" && node.Type == "Seq Scan", label);
        }
    }

    /// <summary>Runs the module's statement and returns every plan node, its rows per loop and the execution time.</summary>
    private static async Task<(
        IReadOnlyList<(string Type, string? Relation, string? Index, double Rows)> Nodes,
        double Milliseconds
    )> PlanAsync(
        string connectionString,
        Guid[] pipelineIds)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.Command(null, "EXPLAIN (ANALYZE, FORMAT JSON) " + PostgresRunRepository.PipelineRunsSql,
            ("pipelines", pipelineIds), ("limit", RunListConstants.DefaultLimit));
        using var plan = JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
        var nodes = new List<(string, string?, string?, double)>();
        void Walk(JsonElement node)
        {
            nodes.Add((node.GetProperty("Node Type").GetString()!,
                node.TryGetProperty("Relation Name", out var relation) ? relation.GetString() : null,
                node.TryGetProperty("Index Name", out var index) ? index.GetString() : null,
                node.GetProperty("Actual Rows").GetDouble()));
            if (node.TryGetProperty("Plans", out var children))
                foreach (var child in children.EnumerateArray())
                    Walk(child);
        }

        Walk(plan.RootElement[0].GetProperty("Plan"));

        return (nodes, plan.RootElement[0].GetProperty("Execution Time").GetDouble());
    }
}
