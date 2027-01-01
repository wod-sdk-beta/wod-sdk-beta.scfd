using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace ScfdSources.Tests.E2E;

/// <summary>A pass of the image queue reads what changed since the one before, and misses no change.</summary>
public sealed partial class ContentSourceAssetsTests
{
    [Fact]
    public async Task QueueMissingAsync_ShouldQueueAnImageAPostGotLater_AndOneOfAPostLinkedLater()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = await fixture.ContentSourceAsync("instagram", "firstpublisher", "official");
        var second = first with { ContentSource = await fixture.DeclareContentSourceAsync("instagram", "secondpublisher", "official") };
        await fixture.CaptureAsync(first, CdnImage);
        await fixture.QueueAssetsAsync();
        (await ImagesAsync(fixture)).Should().Be($"firstpublisher {CdnImage}");

        await fixture.ExecuteAsync(ShowImageSql("true"), ("url", SecondImage));
        await fixture.QueueAssetsAsync();

        (await ImagesAsync(fixture)).Should().Be($"firstpublisher {CdnImage}; firstpublisher {SecondImage}");

        await fixture.ExecuteAsync("""
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability)
            SELECT gen_random_uuid(),@second,post_id,'second-link',url || '/second',url_key,origin_key,role_type,state_since,first_seen_at,last_updated_at,check_capability
            FROM scfd.post_links
            """, ("second", IdOf(second)));
        await fixture.QueueAssetsAsync();

        (await ImagesAsync(fixture)).Should().Be($"firstpublisher {CdnImage}; firstpublisher {SecondImage}; secondpublisher {SecondImage}");
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldQueueTheImageOfAChange_ThatCommitsAfterAPassReadALaterOne()
    {
        const string early = "https://scontent.example.cdninstagram.com/early.jpg", late = "https://scontent.example.cdninstagram.com/late.jpg";
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane);
        await fixture.CaptureAsync(lane);
        await fixture.QueueAssetsAsync();
        string[] posts = await fixture.ScalarAsync<string[]>("SELECT array_agg(id::text ORDER BY id) FROM scfd.posts");
        await using var connection = new NpgsqlConnection(fixture.Database);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using var write = new NpgsqlCommand(ShowImageSql($"id='{posts[0]}'"), connection, transaction);
        write.Parameters.AddWithValue("url", early);
        await write.ExecuteNonQueryAsync();

        await fixture.ExecuteAsync(ShowImageSql($"id='{posts[1]}'"), ("url", late));
        await fixture.QueueAssetsAsync();
        await fixture.QueueAssetsAsync();
        (await ImagesAsync(fixture)).Should().Be($"publisher {late}", "the older transaction is still open");
        await transaction.CommitAsync();
        await fixture.QueueAssetsAsync();

        (await ImagesAsync(fixture)).Should().Be($"publisher {early}; publisher {late}");
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldReadAPostAgain_OnlyWhenTheCutoffMovesOrTheSourceComesBack()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();

        // A transaction that another test holds open on this server makes the pass read its newest posts once more.
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!limit.IsCancellationRequested && await RequeuedAsync("SELECT 1") is not "")
            await Task.Delay(50);
        limit.IsCancellationRequested.Should().BeFalse("no pass reads a post that did not change");
        (await RequeuedAsync("UPDATE scfd.source_image_policy SET collect_after=collect_after-interval '1 day'")).Should().Be($"publisher {CdnImage}");
        await fixture.ExecuteAsync("UPDATE scfd.content_source_settings SET status='unavailable'");
        (await RequeuedAsync("SELECT 1")).Should().BeEmpty();
        (await RequeuedAsync("UPDATE scfd.content_source_settings SET status='active'")).Should().Be($"publisher {CdnImage}");

        // Forgets the jobs, so that only a post read again has one after the pass.
        async Task<string> RequeuedAsync(string change)
        {
            await fixture.ExecuteAsync("DELETE FROM scfd.source_assets; " + change);
            await fixture.QueueAssetsAsync();

            return await ImagesAsync(fixture);
        }
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldReadEveryPostAgain_WhenAnotherServerTakesTheStoreOver()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();

        // A restored store: its new server started later and counts transactions from a lower number.
        await fixture.ExecuteAsync("""
            CREATE SCHEMA other_server;
            CREATE FUNCTION other_server.pg_postmaster_start_time() RETURNS timestamptz LANGUAGE sql STABLE AS $$ SELECT timestamptz '2100-01-01' $$;
            DO $$ BEGIN EXECUTE format('ALTER DATABASE %I SET search_path = other_server, pg_catalog, public', current_database()); END $$
            """);
        fixture.Host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).Clear();
        await fixture.ExecuteAsync(ShowImageSql("true"), ("url", SecondImage));
        await fixture.ExecuteAsync("UPDATE scfd.posts SET images_tx='3'");
        await fixture.QueueAssetsAsync();

        (await ImagesAsync(fixture)).Should().Be($"publisher {CdnImage}; publisher {SecondImage}");
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldReadEveryPostAgain_WhenACopyTakesTheStoresPlaceOnItsServer()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();

        // The copy is from before the pass, so it holds the post without the job.
        await fixture.ExecuteAsync("DELETE FROM scfd.source_assets");
        var store = new NpgsqlConnectionStringBuilder(fixture.Database);
        string name = store.Database!;
        store.Database = "postgres";
        await using (var server = new NpgsqlConnection(store.ConnectionString))
        {
            await server.OpenAsync();
            foreach (string sql in new[]
                     {
                         $"SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname='{name}'", $"CREATE DATABASE \"{name}-copy\" TEMPLATE \"{name}\"",
                         $"DROP DATABASE \"{name}\" WITH (FORCE)", $"ALTER DATABASE \"{name}-copy\" RENAME TO \"{name}\"",
                     })
            {
                await using var step = new NpgsqlCommand(sql, server);
                await step.ExecuteNonQueryAsync();
            }
        }
        NpgsqlConnection.ClearAllPools();
        fixture.Host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).Clear();
        await fixture.QueueAssetsAsync();

        (await ImagesAsync(fixture)).Should().Be($"publisher {CdnImage}");
    }

    [Fact]
    public async Task QueueMissingAsync_ShouldQueueTheRestInTheNextPass_WhenOneFindsMoreThanItQueues()
    {
        await using var fixture = await Fixture.CreateAsync();
        var lane = await fixture.ContentSourceAsync("instagram", "publisher", "official");
        await fixture.CaptureAsync(lane, CdnImage);
        await fixture.QueueAssetsAsync();
        await fixture.ExecuteAsync("""
            WITH copies AS MATERIALIZED (SELECT n,gen_random_uuid() AS post_id FROM generate_series(1,620) n), added AS (
                INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base)
                SELECT c.post_id,p.kind,p.state_since,p.first_seen_at,p.last_updated_at,
                    jsonb_set(p.base,'{media,0,url}',to_jsonb('https://scontent.example.cdninstagram.com/' || c.n || '.jpg'))
                FROM copies c,scfd.posts p RETURNING id
            )
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            SELECT gen_random_uuid(),l.content_source_id,c.post_id,'copy-' || c.n,l.url || c.n,decode(md5('copy' || c.n),'hex'),l.state_since,l.first_seen_at,l.last_updated_at
            FROM copies c JOIN added ON added.id=c.post_id,scfd.post_links l
            """);

        await fixture.QueueAssetsAsync();
        long cut = await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets");
        await fixture.QueueAssetsAsync();

        cut.Should().Be(501);
        (await fixture.ScalarAsync<long>("SELECT count(*) FROM scfd.source_assets")).Should().Be(621);
    }

    /// <summary>Returns the SQL that leaves the posts a condition names with the one image <c>@url</c>.</summary>
    private static string ShowImageSql(string condition)
    {
        return
            $$"""
            UPDATE scfd.posts SET base=jsonb_set(base,'{media}',jsonb_build_array(jsonb_build_object('type','image','url',CAST(@url AS text))))
            WHERE {{condition}}
            """;
    }

    /// <summary>Reads the image jobs as <c>handle url</c>, in that order.</summary>
    private static Task<string> ImagesAsync(Fixture fixture)
    {
        return fixture.ScalarAsync<string>("""
            SELECT COALESCE(string_agg(substring(cs.url from '/([a-z]+)/?$') || ' ' || a.origin_url,'; ' ORDER BY cs.url,a.origin_url),'')
            FROM scfd.source_assets a JOIN scfd.content_sources cs ON cs.id=a.content_source_id WHERE a.kind='image'
            """);
    }
}
