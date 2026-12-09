using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Integration.Engine;

/// <summary>The Post FollowUp Capture backlog as the stage list and the source summary read it from the discovery index:
/// the queued and the failed details apart, the parked ones among the failed.</summary>
public sealed class PipelineStageBacklogTests
{
    [Fact]
    public async Task Backlog_ShouldReportQueuedAndFailedDetailsApart_OnTheStageListAndTheSummary()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdPostSources());
        var registration = await host.RegisterAsync();
        var other = await host.RegisterAsync(pipelineScope: new() { Url = "https://mstar.uz/other" });
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = EngineHost.Data(await registry.GetPipelineAsync(registration.PipelineId));
        var source = EngineHost.Data(await registry.GetPostSourceAsync(pipeline.PostSourceId));
        var elsewhere = EngineHost.Data(await registry.GetPipelineAsync(other.PipelineId));
        // Three queued, two failed (the second parked, as the eighth failure leaves it), one captured and one gone; the
        // other section's queued item counts only there.
        await SeedAsync(host, pipeline, ("pending", false), ("pending", false), ("pending", false), ("failed", false), ("failed", true),
            ("captured", false), ("gone", false));
        await SeedAsync(host, elsewhere, ("pending", false));

        var stages = await scope.ServiceProvider.GetRequiredService<PipelineStages>().ListAsync(pipeline, source, CancellationToken.None);

        stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).Should()
            .Match<PipelineStageModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        stages.Where(stage => stage.Type != WorkType.PostFollowUpCapture).Should().OnlyContain(stage => stage.Failed == null);

        var summary = EngineHost.Data(await scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>().GetSummaryAsync(source.Id));

        summary.Sections.Single(section => section.PipelineId == registration.PipelineId).Stages.Single(stage => stage.Type == WorkType.PostFollowUpCapture).Should()
            .Match<PostSourceStageSummaryModel>(stage => stage.Pending == 3 && stage.Failed == 2);
        summary.Attention.Should().ContainSingle(item => item.Type == PostSourceAttentionType.Backlog && item.PipelineId == registration.PipelineId).Which.Count.Should().Be(5);
    }

    private static async Task SeedAsync(EngineHost host, PipelineModel pipeline, params (string State, bool IsParked)[] rows)
    {
        foreach (var (state, isParked) in rows)
            await host.ExecuteAsync("""
                WITH saved AS (
                    INSERT INTO scfd.discoveries(id,post_source_id,external_key,url,first_seen_at,last_seen_at,detail_state,next_detail_at)
                    VALUES (gen_random_uuid(),@source,@key,'https://mstar.uz/events/'||@key,now(),now(),@state,
                        CASE WHEN @parked THEN 'infinity'::timestamptz ELSE now() END)
                    RETURNING id)
                INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,last_seen_at)
                SELECT @pipeline,id,'https://mstar.uz/sitemap.xml',now() FROM saved
                """, ("source", pipeline.PostSourceId), ("pipeline", pipeline.Id),
                ("key", Guid.NewGuid().ToString("N")), ("state", state), ("parked", isParked));
    }
}
