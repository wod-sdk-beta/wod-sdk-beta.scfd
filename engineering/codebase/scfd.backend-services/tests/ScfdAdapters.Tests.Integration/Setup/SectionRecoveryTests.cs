using AwesomeAssertions;
using ScfdAdapters.Tests.Integration.Afisha;
using ScfdAdapters.Tests.Integration.Marketplace;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>A dead worker or a failing section costs no other work, for each source SCFD collects.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class SectionRecoveryTests
{
    /// <summary>Names the sources SCFD collects.</summary>
    public static TheoryData<string> Sources => ["olx", "afisha"];

    [Theory]
    [MemberData(nameof(Sources))]
    public async Task Stages_ShouldStoreAndDeliverTheItemOnce_WhenAWorkerDiesAfterEachClaim(string source)
    {
        await using var section = await StartAsync(source);
        var host = section.Host;
        string item = section.ServeItem();

        await section.QueuePreviewAsync();
        await LoseAClaimAsync(host);
        await host.DrainAsync();
        await section.QueueFollowUpAsync();
        await LoseAClaimAsync(host);
        await host.DrainAsync();

        section.Origin.Requests.Should().Equal(section.Listing, item);
        (await host.RunsAsync()).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=1",
            "post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        // The dead worker's claim counts as an attempt of the item, never as a failed read of the listed link.
        (await host.ScalarAsync<string>("""
            SELECT string_agg(concat_ws(' ', w.step, w.state, w.attempts, a.attempt, a.outcome), ',' ORDER BY w.created_at, a.attempt)
            FROM scfd.work_item w JOIN scfd.step_attempts a ON a.work_item_id = w.id
            """)).Should().Be("enumerate done 2 1 interrupted,enumerate done 2 2 ok,detail done 2 1 interrupted,detail done 2 2 ok");
        (await DiscoveriesAsync(section)).Should().Be("captured 0");
        var post = (await host.PostsAsync()).Should().ContainSingle().Subject;
        post.Revision.Should().Be(1);
        var delivered = (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Subject;
        (delivered.Type, delivered.PostId).Should().Be((DeliveryEventType.PostNew, post.Id));
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public async Task FollowUp_ShouldFailAlone_WhenTheOriginFailsTheItemsOfOneSection(string source)
    {
        await using var section = await StartAsync(source);
        var (host, neighbour) = (section.Host, section.Neighbour);
        string item = section.ServeItem();
        neighbour.ServeItem();
        await section.RunPreviewAsync();
        await neighbour.RunPreviewAsync();
        section.Origin.Fail(item);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await host.TickAsync()).Should().Be(2, "each section has an item to read");
        await host.DrainAsync();

        (await host.RunsAsync(section.PipelineId))[1].Should().Be("post_follow_up_capture failed detail_failures captured=0 unchanged=0 failed=1 requests=1");
        (await DiscoveriesAsync(section)).Should().Be("failed 1");
        (await host.EventsAsync(section.SubscriptionId)).Should().BeEmpty();
        string stored = await ShouldHaveCollectedAsync(neighbour);

        section.ServeItem();
        int requested = section.Origin.Requests.Count;
        host.Clock.Advance(TimeSpan.FromMinutes(5));
        (await host.TickAsync()).Should().Be(1, "only the failed item is due");
        await host.DrainAsync();

        section.Origin.Requests.Skip(requested).Should().Equal([item], "the section goes on at its failed item, not at its listing");
        (await host.RunsAsync(section.PipelineId))[2].Should().Be("post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        (await DiscoveriesAsync(section)).Should().Be("captured 0");
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
        (await ShouldHaveCollectedAsync(neighbour)).Should().Be(stored);
    }

    [Theory]
    [MemberData(nameof(Sources))]
    public async Task Preview_ShouldFailAlone_WhenTheOriginFailsTheListingOfOneSection(string source)
    {
        await using var section = await StartAsync(source);
        var (host, neighbour) = (section.Host, section.Neighbour);
        var started = host.Clock.GetUtcNow();
        string item = section.ServeItem();
        neighbour.ServeItem();
        section.Origin.Fail(section.Listing);
        await section.QueuePreviewAsync();
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        await neighbour.QueuePreviewAsync();
        await host.DrainAsync();
        await neighbour.QueueFollowUpAsync();
        await host.DrainAsync();

        (await host.RunsAsync(section.PipelineId)).Should().Equal("post_preview_capture failed detail_failures captured=0 unchanged=0 failed=1 requests=1");
        string stored = await ShouldHaveCollectedAsync(neighbour);

        section.ServeItem();
        int requested = section.Origin.Requests.Count;
        // The neighbour's next preview is due a second later.
        host.Clock.SetUtcNow(started + CollectedSection.PreviewEvery);
        (await host.TickAsync()).Should().Be(1, "only the failed section's preview is due");
        await host.DrainAsync();
        (await ShouldHaveCollectedAsync(neighbour)).Should().Be(stored);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.TickAsync();
        await host.DrainAsync();

        section.Origin.Requests.Skip(requested).Should().StartWith(section.Listing).And.ContainSingle(url => url == item);
        (await host.RunsAsync(section.PipelineId)).Skip(1).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=1",
            "post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        (await host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Which.Type.Should().Be(DeliveryEventType.PostNew);
    }

    private static async Task<CollectedSection> StartAsync(string source)
    {
        return source == "olx" ? await OlxSection.StartAsync() : await AfishaSection.StartAsync();
    }

    /// <summary>Claims the next item as a worker that then dies, and waits its lease out.</summary>
    private static async Task LoseAClaimAsync(SetupHost host)
    {
        (await host.ClaimAsync()).Should().NotBeNull();
        (await host.WorkAsync()).Should().BeFalse("the dead worker's lease still holds the source's lane");
        host.Clock.Advance(TimeSpan.FromMinutes(4));
    }

    /// <summary>Checks that a section delivered its one item once, and reads its rows and event as text.</summary>
    private static async Task<string> ShouldHaveCollectedAsync(CollectedSection section)
    {
        (await section.Host.RunsAsync(section.PipelineId)).Should().Equal(
            "post_preview_capture completed exhausted captured=0 unchanged=0 failed=0 requests=1",
            "post_follow_up_capture completed exhausted captured=1 unchanged=0 failed=0 requests=1");
        var delivered = (await section.Host.EventsAsync(section.SubscriptionId)).Should().ContainSingle().Subject;
        delivered.Type.Should().Be(DeliveryEventType.PostNew);

        return delivered.EventId + "\n" + await section.Host.ScalarAsync<string>($"""
            WITH listed AS (
                SELECT d.* FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id = d.id WHERE s.pipeline_id = '{section.PipelineId}')
            SELECT string_agg(line, E'\n' ORDER BY line) FROM (
                SELECT 'run ' || to_jsonb(r)::text AS line FROM scfd.runs r WHERE r.pipeline_id = '{section.PipelineId}'
                UNION ALL SELECT 'page ' || to_jsonb(c)::text FROM scfd.catalog_pages c WHERE c.pipeline_id = '{section.PipelineId}'
                UNION ALL SELECT 'listed ' || to_jsonb(d)::text FROM listed d
                UNION ALL SELECT 'link ' || to_jsonb(l)::text FROM scfd.post_links l JOIN listed d ON d.link_id = l.id
                UNION ALL SELECT 'post ' || to_jsonb(p)::text FROM scfd.posts p JOIN scfd.post_links l ON l.post_id = p.id JOIN listed d ON d.link_id = l.id) AS stored
            """);
    }

    /// <summary>Reads each listed link's state and failed reads in one section, by URL.</summary>
    private static Task<string> DiscoveriesAsync(CollectedSection section)
    {
        return section.Host.ScalarAsync<string>($"""
            SELECT string_agg(d.detail_state || ' ' || d.detail_attempts, ',' ORDER BY d.url)
            FROM scfd.discoveries d JOIN scfd.discovery_scopes s ON s.discovery_id = d.id WHERE s.pipeline_id = '{section.PipelineId}'
            """);
    }
}
