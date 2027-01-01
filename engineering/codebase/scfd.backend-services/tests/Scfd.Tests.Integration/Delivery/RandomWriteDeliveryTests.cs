using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Runs random post writes and checks that every subscription's log still says how each post stands.</summary>
[Collection("Post delivery transactions")]
public sealed class RandomWriteDeliveryTests
{
    // Each row this returns is a broken rule: what the log says of a post against what the subscription wants of it now.
    private const string BrokenRules = """
        WITH state AS (
            SELECT s.id AS subscription,s.type || ' ' || COALESCE(s.name,s.filter_key,'all') || ' post ' || p.id || ' at ' || p.revision AS label,
                p.revision,p.status,p.merged_into IS NOT NULL AS is_merged,content.type AS content,last.type,last.revision AS last_revision,last.payload->>'status' AS last_status,
                CASE WHEN s.type='channel' THEN s.filter_key IS NULL OR p.base->'sourceTags' ? substr(s.filter_key,5)
                    WHEN s.selector->'contentSources'->'include'->0->>'pipelineId' IS NOT NULL THEN found.is_found
                    ELSE COALESCE(jsonb_array_length(s.selector->'contentSources'->'include'),0)=0 END AS is_wanted,
                s.type='selector' OR found.is_found AS is_in_reach
            FROM scfd.subscriptions s CROSS JOIN scfd.posts p
            CROSS JOIN LATERAL (SELECT EXISTS(SELECT 1 FROM scfd.post_links l JOIN scfd.post_link_pipelines f ON f.link_id=l.id WHERE l.post_id=p.id AND l.retired_at IS NULL
                AND f.pipeline_id=COALESCE(s.pipeline_id,CAST(s.selector->'contentSources'->'include'->0->>'pipelineId' AS uuid))) AS is_found) found
            LEFT JOIN LATERAL (SELECT e.type FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND e.post_id=p.id
                AND e.type IN ('post.new','post.changed','post.extracted','post.unmatched') ORDER BY e.id DESC LIMIT 1) content ON true
            LEFT JOIN LATERAL (SELECT e.type,e.revision,e.payload FROM scfd.subscription_event e WHERE e.subscription_id=s.id AND e.post_id=p.id ORDER BY e.id DESC LIMIT 1) last ON true)
        SELECT 'a live post it wants is not held: ' || label FROM state WHERE content IS NULL AND is_wanted AND is_in_reach AND status='live' AND NOT is_merged
        UNION ALL SELECT 'its verdict is not the post''s: ' || label || ' says ' || content FROM state WHERE NOT is_merged AND (content<>'post.unmatched')<>is_wanted
        UNION ALL SELECT 'a held post is not current: ' || label || ' says ' || last_status || ' at ' || last_revision FROM state
            WHERE content<>'post.unmatched' AND NOT is_merged AND (last_revision,last_status)<>(revision,status)
        UNION ALL SELECT 'a merged post does not end so: ' || label || ' says ' || type FROM state WHERE is_merged AND type<>'post.merged'
        UNION ALL SELECT 'an answer rides in ' || type || ': ' || subscription_id || ' post ' || post_id FROM scfd.subscription_event
            WHERE type<>'post.extracted' AND payload->'base'->'extras' ? 'listingAi'
        UNION ALL SELECT 'post.new twice: ' || subscription_id || ' post ' || post_id FROM scfd.subscription_event WHERE type='post.new' GROUP BY subscription_id,post_id HAVING count(*)>1
        UNION ALL SELECT 'two content events at one revision: ' || e.subscription_id || ' post ' || e.post_id || ' at ' || e.revision
            FROM scfd.subscription_event e JOIN scfd.subscriptions s ON s.id=e.subscription_id AND s.type='channel'
            WHERE e.type IN ('post.new','post.changed','post.unmatched') GROUP BY e.subscription_id,e.post_id,e.revision HAVING count(*)>1
        UNION ALL SELECT 'a revision goes back: ' || subscription_id || ' post ' || post_id FROM (SELECT e.*,
            lag(e.revision) OVER (PARTITION BY e.subscription_id,e.post_id ORDER BY e.tx,e.id) AS previous FROM scfd.subscription_event e) ordered WHERE revision<previous
        """;

    [Theory]
    [InlineData(107, 90, 1)]
    [InlineData(115, 90, 1)]
    [InlineData(211, 160, 4)]
    public async Task RandomWrites_ShouldLeaveEveryLogSayingHowThePostStands(
        int seed,
        int writes,
        int writers)
    {
        await using var host = await PostHost.StartAsync();
        host.Clock.AutoAdvanceAmount = TimeSpan.FromSeconds(1);
        var other = await host.ContentSourceAsync("other.uz");
        var second = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = host.ContentSourceId, Scope = new PipelineScope { Url = "https://mstar.uz/second" },
        })).ValueOrThrow().Id;

        async Task<Guid> SubscribeAsync(IDeliveryBroker delivery, SubscriptionDeclaration declaration)
        {
            return (await delivery.SubscribeAsync(declaration)).ValueOrThrow().Id;
        }

        SubscriptionDeclaration Channel(Guid pipeline, string? filter)
        {
            return new()
            {
                TenantId = host.TenantId, PipelineId = pipeline, FilterKey = filter, Context = new Dictionary<string, string> { ["reader"] = Guid.NewGuid().ToString("N") },
            };
        }

        var all = new SubscriptionSelector();
        var none = new SubscriptionSelector { ContentSources = new SelectorContentSources { Include = [new() { ContentSourceId = other }] } };
        var flipping = await SubscribeAsync(host.Delivery, new() { TenantId = host.TenantId, Name = "flipping", Selector = all });
        await SubscribeAsync(host.Delivery, new() { TenantId = host.TenantId, Name = "found", Selector = new() { ContentSources = new() { Include = [new() { PipelineId = second }] } } });
        foreach (var pipeline in new[] { host.PipelineId, second })
            foreach (string? filter in new[] { null, "tag:odd" })
                await SubscribeAsync(host.Delivery, Channel(pipeline, filter));
        int last = 0;

        async Task WriteAsync(int writer)
        {
            await using var services = host.BuildServicesOfOneConnection();
            await using var scope = services.CreateAsyncScope();
            var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
            var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
            var random = new Random(seed * 1000 + writer);
            while (Interlocked.Increment(ref last) is var number && number <= writes)
            {
                string write = await WriteOnceAsync(host, posts, random, number, [host.PipelineId, second], async () =>
                {
                    if (random.Next(3) == 0) await SubscribeAsync(delivery, Channel(random.Next(2) == 0 ? host.PipelineId : second, random.Next(2) == 0 ? null : "tag:odd"));
                    else await delivery.SetSelectorAsync(flipping, new SelectorUpdate { Selector = random.Next(2) == 0 ? all : none });
                });

                if (writers == 1) (await ReadAllAsync(host, BrokenRules, reader => reader.GetString(0))).Should().BeEmpty("write {0} of seed {1} was {2}", number, seed, write);
            }
        }

        await Task.WhenAll(Enumerable.Range(0, writers).Select(WriteAsync));

        (await ReadAllAsync(host, BrokenRules, reader => reader.GetString(0))).Should().BeEmpty("seed {0}", seed);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT type) FROM scfd.subscription_event")).Should().BeGreaterThan(4, "the seed reaches content and lifecycle events");
    }

    /// <summary>Makes one random write over six links of two advertisements and returns what it was.</summary>
    private static async Task<string> WriteOnceAsync(
        PostHost host,
        IPostBroker posts,
        Random random,
        int number,
        Guid[] pipelines,
        Func<Task> subscribeAsync)
    {
        int roll = random.Next(100);
        string key = $"k{random.Next(6)}";

        if (roll < 10)
        {
            await subscribeAsync();
            return "a subscribe or a selector change";
        }
        if (roll < 45)
        {
            int version = random.Next(2);
            int by = random.Next(3);
            string text = $"Version {version} of group {key[1] / 3} in a long advertisement text that is longer than sixty-four characters.";
            Guid? run = by == 2 ? null : await host.ScalarAsync<Guid>("""
                INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
                VALUES(gen_random_uuid(),@pipeline,'capture','manual',now(),now(),'completed','{}') RETURNING id
                """, ("pipeline", pipelines[by]));
            await posts.SaveCaptureAsync(host.ContentSourceId, run, PostStoreTests.Capture(host, key, text),
                PostStoreTests.Envelope($"Group {key[1] / 3}", text) with { SourceTags = [version == 1 ? "odd" : "even"] });
            return $"a capture of {key} by {by}";
        }
        if (roll < 75)
        {
            var (signal, reason) = random.Next(3) switch
            {
                0 => (LinkSignalType.StrongNegative, "direct_410"), 1 => (LinkSignalType.StrongNegative, "direct_404"), _ => (LinkSignalType.Present, "seen_again"),
            };
            await posts.ObserveLinkAsync(host.ContentSourceId, new LinkObservation { ExternalKey = key, SignalType = signal, Reason = reason });
            return $"a check of {key}: {reason}";
        }
        if (roll < 85)
        {
            var merges = await ReadAllAsync(host, "SELECT id FROM scfd.post_merges WHERE undone_at IS NULL ORDER BY id", reader => reader.GetGuid(0));
            if (merges.Count > 0) await posts.UnmergeAsync(merges[random.Next(merges.Count)]);
            return "an unmerge";
        }

        var stored = await ReadAllAsync(host, "SELECT id FROM scfd.posts WHERE merged_into IS NULL ORDER BY id", reader => reader.GetGuid(0));

        if (stored.Count == 0) return "nothing";

        var post = stored[random.Next(stored.Count)];
        if (roll < 93)
        {
            await posts.MergeAsync(post, stored[random.Next(stored.Count)]);
            return "a merge";
        }

        if (await posts.GetPostAsync(post) is Result<PostModel>.Success { Value: var answered }) await LateFinderDeliveryTests.AnswerAsync(posts, answered, $"answer {number}");
        return "an answer";
    }

    private static async Task<List<T>> ReadAllAsync<T>(
        PostHost host,
        string sql,
        Func<NpgsqlDataReader, T> map)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();

        return await connection.ReadAllAsync(null, sql, map, CancellationToken.None);
    }
}
