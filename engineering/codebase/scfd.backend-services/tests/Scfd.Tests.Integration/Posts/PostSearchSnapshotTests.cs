using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.Engine;
using WoD.Sdk.Beta.Be.Foundation.Paging.Models;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Search.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace Scfd.Tests.Integration.Posts;

/// <summary>What a text search ranks and saves when more posts match than it keeps.</summary>
public sealed class PostSearchSnapshotTests
{
    [Fact]
    public async Task StartSearch_ShouldSaveFiveThousandRanksAndSayThereAreMore_WhenMorePostsMatch()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdPostSearch());
        var registration = await host.RegisterAsync();
        var source = await host.ScalarAsync<Guid>("SELECT content_source_id FROM scfd.pipelines WHERE id=@id", ("id", registration.PipelineId));
        using var scope = host.Services.CreateScope();
        var search = scope.ServiceProvider.GetRequiredService<IPostSearchService>();

        await SeedAsync(host, source, 1, 5000);
        var whole = await StartAsync(search, tag: null);

        await SeedAsync(host, source, 5001, 5001);
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        var capped = await StartAsync(search, tag: null);
        var last = EngineHost.Data(await search.ReadSavedPageAsync(new PostSearchReadSavedPageQuery
        {
            Page = new() { SearchId = capped.SearchId, PageToken = 9, HasInitialSearchInputs = false, HasRepeatedDateFields = false },
        }, tenantId: null, CancellationToken.None));

        whole.IsCandidateLimitReached.Should().BeFalse("every match is saved");
        capped.IsCandidateLimitReached.Should().BeTrue();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.search_matches WHERE search_id=@id", ("id", capped.SearchId))).Should().Be(5000);
        (last.Hits.Count, last.HasMore, last.IsCandidateLimitReached).Should().Be((500, false, true));
    }

    [Fact]
    public async Task StartSearch_ShouldFindTheBestAndTheFiltered_WhenTheyRankBehindMoreMatchesThanItReadsFirst()
    {
        await using var host = await EngineHost.StartAsync(services => services.AddScfdPostSearch());
        var registration = await host.RegisterAsync();
        var source = await host.ScalarAsync<Guid>("SELECT content_source_id FROM scfd.pipelines WHERE id=@id", ("id", registration.PipelineId));
        using var scope = host.Services.CreateScope();
        var search = scope.ServiceProvider.GetRequiredService<IPostSearchService>();
        await SeedAsync(host, source, 1, 10_050);
        await host.ExecuteAsync("""
            UPDATE scfd.posts SET published_at = CASE WHEN base->>'title' LIKE 'Exhibition 100%' THEN date '2026-06-01' ELSE date '2025-06-01' END;
            UPDATE scfd.posts SET published_at = '2019-06-01', base = jsonb_set(base, '{title}', '" EXHIBITION "') WHERE base->>'title' = 'Exhibition 7';
            UPDATE scfd.posts SET base = base || '{"title":"Shown once","text":"An exhibition","tags":[{"tag":"topic:rare","tierLevel":"rules"}]}'
            WHERE base->>'title' IN ('Exhibition 8','Exhibition 9');
            """);

        var best = (await StartAsync(search, tag: null)).Hits;
        var tagged = await StartAsync(search, tag: "topic:rare");

        (best[0].Title, best[0].Closeness).Should().Be((" EXHIBITION ", 1), "an exact title comes first, however old");
        best.Skip(1).Should().OnlyContain(hit => hit.Closeness < 1).And.BeInDescendingOrder(hit => hit.Closeness);
        best.Skip(1).Take(60).Should().OnlyContain(hit => hit.PublishedAtUtc!.Value.Year == 2026, "posts equally close are ranked newest first");
        tagged.Hits.Select(hit => hit.Title).Should().Equal("Shown once", "Shown once");
        tagged.IsCandidateLimitReached.Should().BeFalse("the search went on to the last match");
    }

    private static async Task<PostSearchResult> StartAsync(IPostSearchService search, string? tag)
    {
        return EngineHost.Data(await search.StartSearchAsync(new PostSearchStartQuery
        {
            SearchText = "exhibition", ModeType = PostSearchModeType.Text, Pagination = new IndexedPaginationModel { PageIndex = 0, PageSize = 500 },
            Tag = tag, ShouldIncludeAnswer = false, ContentSourceFilter = new PostSearchSourceFilter(), HasRepeatedDateFields = false,
        }, tenantId: null, CancellationToken.None));
    }

    /// <summary>Writes the numbered posts of a source, each matching the search, with its one link.</summary>
    private static Task SeedAsync(
        EngineHost host,
        Guid source,
        int first,
        int last)
    {
        return host.ExecuteAsync("""
            WITH sample AS MATERIALIZED (
                SELECT n, gen_random_uuid() AS post_id, gen_random_uuid() AS link_id FROM generate_series(@first, @last) n
            ), posts AS (
                INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base,field_prov)
                SELECT post_id,'event',now(),now(),now(),jsonb_build_object('title','Exhibition ' || n,
                    'extraction',jsonb_build_object('normVersion','test@1','rulesVersion','test@1')),jsonb_build_object('title',link_id::text)
                FROM sample RETURNING id
            )
            INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,state_since,first_seen_at,last_updated_at)
            SELECT link_id,@source,post_id,'n' || n,'https://mstar.uz/n/' || n,decode(md5('n' || n),'hex'),now(),now(),now()
            FROM sample JOIN posts ON id=post_id
            """, ("source", source), ("first", first), ("last", last));
    }
}
