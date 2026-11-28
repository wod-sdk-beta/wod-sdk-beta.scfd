using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;

namespace Harvest.Tests.Integration.Engine;

/// <summary>Pages a long run history across a source's pipelines over PostgreSQL: the keyset SQL, the index it reads through
/// and the whole-history counts.</summary>
public sealed class SourceRunPagesTests
{
    private const int RunCount = 10_000;
    private const string KeysetIndex = "ix_harvest_runs_pipeline_keyset";
    private static readonly DateTimeOffset Newest = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ListBySource_ShouldPageTenThousandRunsOverThreePipelines_WithoutSkipOrRepeat_ThroughTheKeysetIndex()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var first = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var pipelines = new List<Guid> { first.Id };
        foreach (var section in new[] { "concerts", "theatre" })
            pipelines.Add(EngineHost.Data(await registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContainerId = registration.ContainerId, SourceId = first.SourceId,
                Scope = new PipelineScope { Url = $"https://mstar.uz/{section}" },
            })).Id);

        // Five runs share each queue time, so ties fall within a pipeline as well as across them. Every seventh run failed;
        // every eleventh stopped partway, at its page limit (no attention) or its request budget (attention).
        await host.ExecuteAsync("""
            INSERT INTO harvest_runs(id,container_id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,completion_reason,finished_at)
            SELECT gen_random_uuid(), @container, (@pipelines)[1 + n % 3], 'capture', 'schedule',
                   @newest - make_interval(secs => n), @newest - make_interval(secs => n / 5),
                   CASE WHEN n % 7 = 0 THEN 'failed' WHEN n % 11 = 0 THEN 'partial' ELSE 'completed' END,
                   CASE WHEN n % 7 = 0 THEN 'execution_failed' WHEN n % 11 = 0 AND n % 2 = 0 THEN 'page_limit'
                        WHEN n % 11 = 0 THEN 'request_limit' ELSE 'exhausted' END,
                   @newest - make_interval(secs => n / 5) + interval '30 seconds'
            FROM generate_series(0, @last) AS n;
            ANALYZE harvest_runs;
            """, ("container", registration.ContainerId), ("pipelines", pipelines.ToArray()), ("newest", Newest), ("last", RunCount - 1));
        int attention = Enumerable.Range(0, RunCount).Count(n => n % 7 == 0 || n % 11 == 0 && n % 2 != 0);

        var read = new List<RunModel>(RunCount);
        string? token = null;
        do
        {
            var page = EngineHost.Data(await runs.ListBySourceAsync(first.SourceId,
                new SourceRunQuery { PageToken = token, PageSize = SourceRunQuery.MaxPageSize }));
            page.TotalCount.Should().Be(RunCount);
            read.AddRange(page.Items);
            token = page.NextPageToken;
            if (token is null)
            {
                page.Counts.All.Should().Be(RunCount);
                page.Counts.NeedsAttention.Should().Be(attention);
                page.Counts.Pipelines.Select(row => row.PipelineId).Should().BeEquivalentTo(pipelines);
                page.Counts.Pipelines.Sum(row => row.All).Should().Be(RunCount);
            }
        }
        while (token is not null && read.Count <= RunCount);

        read.Should().HaveCount(RunCount);
        read.Select(run => run.Id).Should().OnlyHaveUniqueItems();
        read.Zip(read.Skip(1)).Should().OnlyContain(pair => pair.First.QueuedAtUtc > pair.Second.QueuedAtUtc
            || pair.First.QueuedAtUtc == pair.Second.QueuedAtUtc && pair.First.Id.CompareTo(pair.Second.Id) > 0,
            "pages follow the queue time, then the run id, both descending");
        read.Count(run => run.NeedsAttention).Should().Be(attention);

        var middle = read[RunCount / 2];
        foreach (var (label, flag, after) in new (string, bool?, RunModel?)[] { ("first page", null, null), ("a later page", null, middle),
                     ("the attention filter", true, middle) })
        {
            var nodes = await PlanAsync(host.ConnectionString, first.SourceId, flag, after);
            nodes.Should().Contain(node => node.Relation == "harvest_runs" && node.Index == KeysetIndex, label);
            nodes.Should().NotContain(node => node.Relation == "harvest_runs" && node.Type == "Seq Scan", label);
        }
    }

    /// <summary>Plans one page of the module's own SQL and returns every plan node's type, relation and index.</summary>
    private static async Task<IReadOnlyList<(string Type, string? Relation, string? Index)>> PlanAsync(string connectionString, Guid sourceId,
        bool? attention, RunModel? after)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = EngineSql.Command(connection, null, "EXPLAIN (FORMAT JSON) " + ModuleRunBroker.SourceRunPageSql,
            ("source", sourceId), ("pipeline", null), ("attention", attention), ("queued", after?.QueuedAtUtc), ("after", after?.Id),
            ("take", SourceRunQuery.DefaultPageSize + 1));
        using var plan = JsonDocument.Parse((string)(await command.ExecuteScalarAsync())!);
        var nodes = new List<(string, string?, string?)>();
        void Walk(JsonElement node)
        {
            nodes.Add((node.GetProperty("Node Type").GetString()!,
                node.TryGetProperty("Relation Name", out var relation) ? relation.GetString() : null,
                node.TryGetProperty("Index Name", out var index) ? index.GetString() : null));
            if (node.TryGetProperty("Plans", out var children))
                foreach (var child in children.EnumerateArray())
                    Walk(child);
        }

        Walk(plan.RootElement[0].GetProperty("Plan"));

        return nodes;
    }
}
