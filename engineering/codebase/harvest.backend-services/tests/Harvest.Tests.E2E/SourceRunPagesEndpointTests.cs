using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Harvest.Tests.E2E;

/// <summary>Checks <c>GET api/sources/{id}/runs</c> through the real API: its access policy, the container boundary, the
/// keyset token and the whole-history counts.</summary>
[Collection(HarvestApiCollection.Name)]
public sealed class SourceRunPagesEndpointTests(HarvestApiFixture fixture)
{
    [Fact]
    public async Task SourceRuns_ShouldRequireAnApiKeyWithPipelinesRead_AndHideAnotherTenantsSource()
    {
        using var operatorClient = fixture.CreateClient(HarvestApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        using var anonymous = fixture.CreateClient();
        using var reader = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "pipelines:read"));
        using var postsOnly = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "posts:read"));

        await ExpectAsync(anonymous.GetAsync($"/api/sources/{own.SourceId}/runs"), HttpStatusCode.Unauthorized);
        await ExpectAsync(postsOnly.GetAsync($"/api/sources/{own.SourceId}/runs"), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync($"/api/sources/{own.SourceId}/runs"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/sources/{other.SourceId}/runs"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/sources/{Guid.NewGuid()}/runs"), HttpStatusCode.NotFound);
        await ExpectAsync(operatorClient.GetAsync($"/api/sources/{other.SourceId}/runs"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task SourceRuns_ShouldPageWithTokens_FilterOnTheServer_AndRefuseAnAlteredToken()
    {
        using var operatorClient = fixture.CreateClient(HarvestApiFixture.OperatorKey);
        var lane = await LaneAsync(operatorClient);
        using var reader = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, "pipelines:read"));
        var start = new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);
        await SeedAsync(lane, start, ("completed", "exhausted"), ("failed", "execution_failed"), ("partial", "page_limit"));
        string runs = $"/api/sources/{lane.SourceId}/runs";

        var all = await DataAsync(await reader.GetAsync(runs));

        all.GetProperty("pageSize").GetInt32().Should().Be(30);
        all.GetProperty("totalCount").GetInt32().Should().Be(3);
        all.TryGetProperty("nextPageToken", out _).Should().BeFalse("the last page carries no token");
        all.GetProperty("items").EnumerateArray().Select(run => (run.GetProperty("status").GetString(), run.GetProperty("needsAttention").GetBoolean()))
            .Should().Equal(("partial", false), ("failed", true), ("completed", false));
        var counts = all.GetProperty("counts");
        counts.GetProperty("all").GetInt32().Should().Be(3);
        counts.GetProperty("needsAttention").GetInt32().Should().Be(1);
        var section = counts.GetProperty("pipelines").EnumerateArray().ToArray().Should().ContainSingle().Subject;
        section.GetProperty("pipelineId").GetString().Should().Be(lane.PipelineId);
        section.GetProperty("all").GetInt32().Should().Be(3);
        section.GetProperty("needsAttention").GetInt32().Should().Be(1);

        var attention = await DataAsync(await reader.GetAsync($"{runs}?needsAttention=true&pipelineId={lane.PipelineId}"));
        attention.GetProperty("items").EnumerateArray().ToArray().Should().ContainSingle().Which.GetProperty("status").GetString().Should().Be("failed");
        attention.GetProperty("totalCount").GetInt32().Should().Be(1);

        var first = await DataAsync(await reader.GetAsync($"{runs}?pageSize=2"));
        var token = first.GetProperty("nextPageToken").GetString()!;
        var second = await DataAsync(await reader.GetAsync($"{runs}?pageSize=2&pageToken={Uri.EscapeDataString(token)}"));
        second.GetProperty("items").EnumerateArray().ToArray().Should().ContainSingle().Which.GetProperty("status").GetString().Should().Be("completed");

        using var altered = await reader.GetAsync($"{runs}?pageSize=2&pageToken={Uri.EscapeDataString(token[..^4])}");
        var problem = await altered.Content.ReadAsStringAsync();

        altered.StatusCode.Should().Be(HttpStatusCode.BadRequest, problem);
        using var json = JsonDocument.Parse(problem);
        json.RootElement.GetProperty("messageKey").GetString().Should().Be("PageTokenInvalid");
    }

    /// <summary>Writes finished runs into the lane's pipeline, a minute apart and oldest first.</summary>
    private async Task SeedAsync(Lane lane, DateTimeOffset start, params (string Status, string Reason)[] runs)
    {
        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        for (int index = 0; index < runs.Length; index++)
        {
            await using var command = new NpgsqlCommand("""
                INSERT INTO harvest_runs(id,container_id,pipeline_id,kind,trigger,scheduled_for,queued_at,status,completion_reason,finished_at)
                VALUES(gen_random_uuid(),@container,@pipeline,'capture','schedule',@queued,@queued,@status,@reason,@queued)
                """, connection);
            command.Parameters.AddWithValue("container", Guid.Parse(lane.ContainerId));
            command.Parameters.AddWithValue("pipeline", Guid.Parse(lane.PipelineId));
            command.Parameters.AddWithValue("queued", start.AddMinutes(index));
            command.Parameters.AddWithValue("status", runs[index].Status);
            command.Parameters.AddWithValue("reason", runs[index].Reason);
            await command.ExecuteNonQueryAsync();
        }
    }

    private static async Task<Lane> LaneAsync(HttpClient client)
    {
        var tenant = await DataAsync(await PostAsync(client, "/api/tenants", new { slug = "runs-" + Unique(), name = "Run pages tenant" }));
        var tenantId = tenant.GetProperty("id").GetString()!;
        var container = await DataAsync(await PostAsync(client, "/api/containers", new { kind = "private", tenantId }));
        var containerId = container.GetProperty("id").GetString()!;
        var source = await DataAsync(await PostAsync(client, "/api/sources", new
        {
            containerId, family = "site", handle = "runs-" + Unique() + ".example", coverage = "whole", completeness = "complete",
            posture = "ownFetch",
        }));
        var sourceId = source.GetProperty("id").GetString()!;
        var pipeline = await DataAsync(await PostAsync(client, "/api/pipelines", new { containerId, sourceId }));

        return new(tenantId, containerId, sourceId, pipeline.GetProperty("id").GetString()!);
    }

    private static async Task<string> KeyAsync(HttpClient client, string tenant, params string[] scopes)
    {
        var issued = await DataAsync(await PostAsync(client, $"/api/tenants/{tenant}/api-keys", new { name = "run-pages", scopes }));

        return issued.GetProperty("secret").GetString()!;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body) =>
        await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));

    private static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var content = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(content);
            using var json = JsonDocument.Parse(content);
            return json.RootElement.GetProperty("data").Clone();
        }
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];
    private sealed record Lane(string TenantId, string ContainerId, string SourceId, string PipelineId);
}
