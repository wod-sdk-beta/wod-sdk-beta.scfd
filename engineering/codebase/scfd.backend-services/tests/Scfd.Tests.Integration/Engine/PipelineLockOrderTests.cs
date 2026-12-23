using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A scheduler tick and an import of one source both reach several pipeline rows, each in its own order.</summary>
public sealed class PipelineLockOrderTests
{
    private const string RowWaiters =
        "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock' AND wait_event IN ('transactionid','tuple')";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Tick_ShouldQueueEveryDuePipeline_WhileAnImportHoldsTheirRowsInAnotherOrder(bool turnsOff)
    {
        await using var host = await EngineHost.StartAsync();
        // A preview of an unpublished section fails as it is queued, so the tick also turns its pipeline off.
        var type = turnsOff ? WorkType.PostPreviewCapture : WorkType.Capture;
        var pipelines = new List<Guid>();
        foreach (string section in new[] { "a", "b", "c" })
        {
            pipelines.Add((await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/unpublished-" + section },
                schedules: [new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2) }])).PipelineId);
            host.Clock.Advance(TimeSpan.FromSeconds(1));
        }
        // The import reaches the rows as a, b, c. The tick takes c and then a; b is not due and holds the import back.
        var now = host.Clock.GetUtcNow();
        foreach (var (pipeline, due) in pipelines.Zip([now.AddMinutes(-1), now.AddDays(1), now.AddMinutes(-2)]))
            await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@id; UPDATE scfd.pipelines SET auto_off_after=1 WHERE id=@id",
                ("due", due), ("id", pipeline));
        var source = await host.ScalarAsync<Guid>("SELECT DISTINCT content_source_id FROM scfd.pipelines");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id='{pipelines[1]}' FOR UPDATE", rival, held))
            await take.ExecuteNonQueryAsync();

        var importing = Task.Run(() => ImportAsync(host, source));
        await UntilAsync(async () => await host.ScalarAsync<long>(RowWaiters) == 1);
        var ticking = Task.Run(() => TickAsync(host));
        await UntilAsync(async () => ticking.IsCompleted || await host.ScalarAsync<long>(RowWaiters) == 2);
        await held.RollbackAsync();

        (await ticking).Should().Be(2, "a slot that lost a deadlock would wait for the next tick");
        (await importing).Should().BeOfType<Result<CaptureSaveResult>.Success>();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(3);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE is_enabled")).Should().Be(turnsOff ? 1 : 3);
    }

    private static async Task<int> TickAsync(EngineHost host)
    {
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();
    }

    private static async Task<Result<CaptureSaveResult>> ImportAsync(EngineHost host, Guid source)
    {
        const string url = "https://mstar.uz/events/imported";
        using var scope = host.Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<IPostBroker>().SaveCaptureAsync(source, null, new Capture
        {
            ExternalKey = "imported", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = host.Clock.GetUtcNow(),
            Body = "text"u8.ToArray(), ContentProjection = "text", HttpStatus = 200, ContentType = "text/html",
        }, PostStoreTests.Envelope("An imported event", "text"));
    }

    private static async Task UntilAsync(Func<Task<bool>> isReached)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await isReached())
            await Task.Delay(10, deadline.Token);
    }
}
