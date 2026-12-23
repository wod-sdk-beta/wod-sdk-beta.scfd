using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>Reads an OLX section again after an empty page, a stopped walk or a crash that follows a stored post.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class OlxReplayTests
{
    /// <summary>Reads every attempt, listed ad and section membership as one line each.</summary>
    private const string History = """
        SELECT string_agg(line, E'\n' ORDER BY line) FROM (
            SELECT 'attempt ' || to_jsonb(a)::text AS line FROM scfd.step_attempts a
            UNION ALL SELECT concat_ws(' ', 'listed', d.id, d.url, d.first_seen_at) FROM scfd.discoveries d
            UNION ALL SELECT concat_ws(' ', 'section', s.pipeline_id, s.discovery_id, s.catalog_url) FROM scfd.discovery_scopes s) AS stored
        """;

    [Fact]
    public async Task Preview_ShouldKeepEveryAttemptAndListedAd_WhenItIsReplayedOverEmptyPagesAndFailedAdsRetry()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        string unreadable = OlxSection.AdUrl("Dd004");
        section.Origin.Serve(OlxSection.Catalog, OlxSection.GridWithNextPage(OlxSection.AdUrl("Aa001"), unreadable));
        section.Origin.Serve(OlxSection.SecondPage, OlxSection.Grid(OlxSection.AdUrl("Bb002")));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        section.Origin.Serve(OlxSection.AdUrl("Bb002"), OlxSection.Ad("Bb002"));
        section.Origin.Serve(unreadable, "<h1>Unrecognized source layout</h1>");
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        await host.DrainAsync();
        string[] first = (await host.ScalarAsync<string>(History)).Split('\n');
        var events = (await host.EventsAsync(section.SubscriptionId)).Select(item => item.EventId).ToArray();
        events.Should().HaveCount(2);

        foreach (string page in new[] { OlxSection.Catalog, OlxSection.SecondPage })
            section.Origin.Serve(page, "<div data-testid='no-results'>none</div>");
        host.Clock.Advance(OlxSection.PreviewEvery);
        await host.TickAsync();
        await host.DrainAsync();

        string[] replayed = (await host.ScalarAsync<string>(History)).Split('\n');
        replayed.Should().Contain(first, "an empty page and a second failure add history and remove none");
        replayed.Length.Should().BeGreaterThan(first.Length);
        section.Origin.Requests.Count(url => url == unreadable).Should().Be(2, "the failed ad is tried again");
        (await host.ScalarAsync<string>("SELECT string_agg(detail_state || ' ' || detail_attempts, ',' ORDER BY url) FROM scfd.discoveries"))
            .Should().Be("captured 0,captured 0,failed 2");
        (await host.EventsAsync(section.SubscriptionId)).Select(item => item.EventId).Should().Equal(events);
    }

    [Fact]
    public async Task Preview_ShouldResumeTheFirstSectionsCursor_WhenASecondSectionRestartsItsWalk()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.GridWithNextPage(OlxSection.AdUrl("Aa001")));
        section.Origin.Serve(OlxSection.SecondPage, OlxSection.Grid(OlxSection.AdUrl("Bb002")));
        section.Origin.Serve(OlxSourceAdapter.HouseRentCatalog, OlxSection.Grid(OlxSection.AdUrl("Cc003")));
        await host.EnableStageAsync(section.PipelineId, WorkType.PostPreviewCapture, OlxSection.PreviewEvery);
        (await host.TickAsync()).Should().Be(1);
        (await host.WorkAsync()).Should().BeTrue("page one is read and page two waits on the cursor");
        var stopped = await host.ScalarAsync<Guid>("SELECT id FROM scfd.runs");
        await host.ValueAsync<IRunBroker, RunModel>(runs => runs.CancelAsync(stopped));
        var houses = await host.ScalarAsync<Guid>("SELECT id FROM scfd.pipelines WHERE target_key = 'houses_rent'");
        var pipeline = await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(houses));
        var source = await host.ValueAsync<IRegistrationBroker, ContentSourceModel>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var restarting = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = OlxSection.PreviewEvery, IsEnabled = true,
            Stage = new() { BatchSize = 10, WalkType = DiscoveryWalkType.Full },
        };
        await host.ValueAsync<PipelineStages, bool>(stages => stages.SaveAsync(pipeline, source, restarting, seedOnly: false, CancellationToken.None));
        (await host.TickAsync()).Should().Be(1, "the second section is due");
        await host.DrainAsync();

        (await host.ScalarAsync<string>(
                $"SELECT coalesce(string_agg(target, ','), '') FROM scfd.catalog_pages WHERE pipeline_id = '{section.PipelineId}' AND completed_at IS NULL"))
            .Should().Be(OlxSection.SecondPage);
        int requested = section.Origin.Requests.Count;
        host.Clock.Advance(OlxSection.PreviewEvery);
        await host.TickAsync();
        await host.DrainAsync();

        section.Origin.Requests.Skip(requested).Should().Contain(OlxSection.SecondPage).And.NotContain(OlxSection.Catalog);
    }

    [Fact]
    public async Task FollowUp_ShouldResumeWithoutASecondEvent_WhenTheWorkerStopsAfterThePostWasStored()
    {
        await using var section = await OlxSection.StartAsync();
        var host = section.Host;
        section.Origin.Serve(OlxSection.Catalog, OlxSection.Grid(OlxSection.AdUrl("Aa001")));
        section.Origin.Serve(OlxSection.AdUrl("Aa001"), OlxSection.Ad("Aa001"));
        await section.RunPreviewAsync();
        await section.QueueFollowUpAsync();
        // The item's own completion fails, after the post and its event have committed in the save's transaction.
        await host.ExecuteAsync("""
            CREATE FUNCTION scfd.fail_completion() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'worker stopped'; END $$;
            CREATE TRIGGER fail_completion BEFORE UPDATE ON scfd.work_item FOR EACH ROW
                WHEN (OLD.state = 'running' AND NEW.state <> 'running') EXECUTE FUNCTION scfd.fail_completion();
            """);

        await FluentActions.Awaiting(() => host.WorkAsync()).Should().ThrowAsync<PostgresException>().WithMessage("*worker stopped*");

        (await host.PostsAsync()).Should().ContainSingle();
        var stored = (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Subject;
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("pending", "the run did not record the read");

        await host.ExecuteAsync("DROP TRIGGER fail_completion ON scfd.work_item");
        host.Clock.Advance(TimeSpan.FromMinutes(4));
        await host.DrainAsync();

        section.Origin.Requests.Count(url => url == OlxSection.AdUrl("Aa001")).Should().Be(2, "the retry reads the ad again");
        (await host.PostsAsync()).Should().ContainSingle().Which.Revision.Should().Be(1);
        var events = await host.EventsAsync(section.SubscriptionId);
        events.Should().ContainSingle().Which.EventId.Should().Be(stored.EventId);
        events.Should().OnlyContain(item => item.Type == DeliveryEventType.PostNew);
        (await host.ScalarAsync<string>("SELECT detail_state FROM scfd.discoveries")).Should().Be("captured");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.runs WHERE status IN ('queued', 'running')")).Should().Be(0);
    }
}
