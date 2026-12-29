using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Integration.Sources;

/// <summary>What a page of a large source costs: the scan opens each stored document once, the page's in full.</summary>
public sealed class ContentSourceScanCostTests
{
    private const string Handle = "large.example";

    [Fact]
    public async Task Scans_ShouldOpenEachDocumentOnce_ForASourceOfTwentyThousandPosts()
    {
        await using var host = await ContentSourceHost.StartAsync(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero));
        var source = (await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(Handle, ContentSourceReadMethod.Sitemap) with
            {
                ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync(Handle),
            },
        })).ValueOrThrow().Id;
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await BulkPosts.InsertAsync(connection);
        await connection.ExecuteAsync(null, """
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            SELECT id,@source,id,id::text,'https://large.example/' || id,decode(md5(id::text),'hex'),first_seen_at,first_seen_at,first_seen_at FROM scfd.posts;
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,timeframe_type,status,created_at)
            SELECT id,sha256(id::text::bytea),1,'event','upcoming','done',first_seen_at FROM scfd.posts;
            """, CancellationToken.None, ("source", source));
        await connection.ExecuteAsync(null, "VACUUM ANALYZE", CancellationToken.None);

        var documents = await QueryPlan.PagesAsync(connection, BulkPosts.OpenOnceSql);
        var posts = await QueryPlan.PagesAsync(connection, PostgresContentSourceOverviewReadRepository.PostsScanSql,
            ("source", source), ("post_id", null), ("search", "post"));
        var processed = await QueryPlan.PagesAsync(connection, PostgresContentSourceOverviewReadRepository.ProcessedScanSql,
            ("source", source), ("search", "post"));

        documents.Should().BeGreaterThan(2 * BulkPosts.Count, "each document stands outside its row, so opening it reads pages of its own");
        posts.Should().BeLessThan(documents * 3 / 2, "a second look at the documents would double them");
        processed.Should().BeLessThan(documents * 5 / 2, "the tags are looked up per post, the documents and the captures are not read again");

        var page = (await host.Overview.QueryContentSourcePostsAsync(source, new ContentSourcePostQuery { Search = "post" })).ValueOrThrow();
        (page.Total, page.Matched, page.Items.Count).Should().Be((BulkPosts.Count, BulkPosts.Count, ContentSourcePostQuery.DefaultLimit));
        page.Facets.Single(facet => facet.Key == ContentSourcePostFilterKeys.Language).Options.Select(option => (option.Value, option.Count))
            .Should().Equal(("ru", BulkPosts.Count * 3 / 4), ("uz", BulkPosts.Count / 4));
        var tagged = (await host.Overview.QueryContentSourceProcessedAsync(source, new ContentSourceProcessedQuery())).ValueOrThrow();
        tagged.Items.Select(post => post.Title).Should().Equal(Enumerable.Range(1, ContentSourceProcessedQuery.DefaultLimit).Select(n => $"Post {n}"));
    }
}
