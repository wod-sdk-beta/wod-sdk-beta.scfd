using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Scfd.Tests.E2E;

/// <summary>Checks <c>GET api/pipelines/{id}/discoveries</c> through the real API: pages, status and cursor.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class PipelineDiscoveriesEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task Discoveries_ShouldPageByTheCursor_AloneAndWithAStatus_AndRefuseAForeignOne()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        string host = "discoveries-" + Guid.NewGuid().ToString("N")[..12] + ".example";
        string contentSourceId = await fixture.DeclareContentSourceAsync(host);
        string pipeline = await PipelineAsync(client, contentSourceId, $"https://{host}/one");
        string other = await PipelineAsync(client, contentSourceId, $"https://{host}/two");
        // Every third listing failed; the pairs share a first sighting, so a page may end between two equal times.
        await SeedAsync(contentSourceId, pipeline, 9);
        await SeedAsync(contentSourceId, other, 2);

        (await PagesAsync(client, pipeline, "limit=2")).Should().Equal(["9,8", "7,6", "5,4", "3,2", "1"], "the newest found comes first");
        (await PagesAsync(client, pipeline, "limit=2&status=failed")).Should().Equal("9,6", "3");

        var foreign = await PageAsync(client, other, "limit=1");
        foreach (string cursor in new[] { foreign.GetProperty("next").GetString()!, "not-a-cursor" })
        {
            using var refused = await client.GetAsync($"/api/pipelines/{pipeline}/discoveries?cursor={Uri.EscapeDataString(cursor)}");

            refused.StatusCode.Should().Be(HttpStatusCode.BadRequest, await refused.Content.ReadAsStringAsync());
        }
    }

    /// <summary>Follows the cursor from the first page to the last, returning each page's listing numbers.</summary>
    private static async Task<List<string>> PagesAsync(HttpClient client, string pipeline, string query)
    {
        var pages = new List<string>();
        for (string cursor = ""; pages.Count < 10;)
        {
            var page = await PageAsync(client, pipeline, query + cursor);
            pages.Add(string.Join(',', page.GetProperty("data").EnumerateArray().Select(row => row.GetProperty("title").GetString())));

            if (!page.GetProperty("hasMore").GetBoolean())
                break;

            cursor = "&cursor=" + Uri.EscapeDataString(page.GetProperty("next").GetString()!);
        }

        return pages;
    }

    /// <summary>Writes listings 1 to <paramref name="count"/> into a pipeline, two to a minute, oldest first.</summary>
    private async Task SeedAsync(string contentSourceId, string pipeline, int count)
    {
        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            WITH saved AS (
                INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,title,first_seen_at,last_seen_at,next_detail_at,detail_state)
                SELECT CAST(lpad(to_hex(n),8,'0') || substr(gen_random_uuid()::text,9) AS uuid),@source,@pipeline || '-' || n,
                    'https://listings.example/' || n,n::text,now(),now(),now(),CASE WHEN n%3=0 THEN 'failed' ELSE 'pending' END
                FROM generate_series(1,@count) n
                RETURNING id,title)
            INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,first_seen_at,last_seen_at)
            SELECT CAST(@pipeline AS uuid),id,'https://listings.example/',timestamptz '2026-11-20T09:00:00Z' + (title::integer+1)/2 * interval '1 minute',now()
            FROM saved
            """, connection);
        command.Parameters.AddWithValue("source", Guid.Parse(contentSourceId));
        command.Parameters.AddWithValue("pipeline", pipeline);
        command.Parameters.AddWithValue("count", count);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<string> PipelineAsync(HttpClient client, string contentSourceId, string url)
    {
        string body = JsonSerializer.Serialize(new { contentSourceId, scope = new { url } });
        var pipeline = await DataAsync(await client.PostAsync("/api/pipelines", new StringContent(body, Encoding.UTF8, "application/json")));

        return pipeline.GetProperty("id").GetString()!;
    }

    private static async Task<JsonElement> PageAsync(HttpClient client, string pipeline, string query) =>
        await DataAsync(await client.GetAsync($"/api/pipelines/{pipeline}/discoveries?{query}"));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            string content = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(content);
            using var json = JsonDocument.Parse(content);
            return json.RootElement.GetProperty("data").Clone();
        }
    }
}
