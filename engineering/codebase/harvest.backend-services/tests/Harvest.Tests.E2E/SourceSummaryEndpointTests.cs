using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;

namespace Harvest.Tests.E2E;

/// <summary>A source's Overview tab summary on the wire: its JSON shape — stages, attention and day buckets with camelCase
/// labels, ISO durations and stage-keyed run counts — and its access, which follows the other source overview reads.</summary>
[Collection(HarvestApiCollection.Name)]
public sealed class SourceSummaryEndpointTests(HarvestApiFixture fixture)
{
    [Fact]
    public async Task Summary_ShouldRequireAnAuthenticatedCaller()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/sources/00000000-0000-0000-0000-000000000001/summary");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Operator_ShouldReadTheSummary_InTheContractShape()
    {
        using var admin = fixture.CreateClient(HarvestApiFixture.OperatorKey);
        var lane = await LaneAsync(admin);

        var quiet = await DataAsync(await admin.GetAsync($"/api/sources/{lane.SourceId}/summary"));

        Keys(quiet).Should().BeEquivalentTo("sourceId", "sections", "attention", "days");
        quiet.GetProperty("sourceId").GetString().Should().Be(lane.SourceId);
        quiet.GetProperty("attention").GetArrayLength().Should().Be(0);
        quiet.GetProperty("days").GetArrayLength().Should().Be(0);
        var section = quiet.GetProperty("sections").EnumerateArray().Single();
        Keys(section).Should().BeEquivalentTo("pipelineId", "name", "subscribers", "stages");
        section.GetProperty("name").GetString().Should().Be("Whole site");
        section.GetProperty("subscribers").GetInt32().Should().Be(0);
        var stages = section.GetProperty("stages").EnumerateArray().ToList();
        stages.Select(stage => stage.GetProperty("kind").GetString()).Should().Equal("discover", "harvest", "process");
        Keys(stages[0]).Should().BeEquivalentTo("kind", "mode", "overdue");
        stages[0].GetProperty("mode").GetString().Should().Be("onDemand");
        Keys(stages[1]).Should().BeEquivalentTo("kind", "mode", "every", "overdue", "pending");
        stages[1].GetProperty("mode").GetString().Should().Be("scheduled");
        stages[1].GetProperty("every").GetString().Should().Be("PT1H");
        stages[1].GetProperty("overdue").GetBoolean().Should().BeFalse();
        stages[1].GetProperty("pending").GetInt64().Should().Be(0);

        // A manual harvest with nothing waiting completes at once; a discovery cancelled before it ran is a warning.
        await DataAsync(await admin.PostAsync("/api/runs", Json(new { pipelineId = lane.PipelineId, kind = "harvest" })));
        var discover = await DataAsync(await admin.PostAsync("/api/runs", Json(new { pipelineId = lane.PipelineId, kind = "discover" })));
        await DataAsync(await admin.PostAsync($"/api/runs/{discover.GetProperty("id").GetString()}/cancel", Json(new { })));
        await CaptureAsync(admin, lane, "Concert");

        var busy = await DataAsync(await admin.GetAsync($"/api/sources/{lane.SourceId}/summary"));

        var item = busy.GetProperty("attention").EnumerateArray().Single();
        Keys(item).Should().BeEquivalentTo("kind", "severity", "pipelineId", "stageKind", "at");
        item.GetProperty("kind").GetString().Should().Be("stageFailed");
        item.GetProperty("severity").GetString().Should().Be("warning");
        item.GetProperty("stageKind").GetString().Should().Be("discover");
        item.GetProperty("pipelineId").GetString().Should().Be(lane.PipelineId);
        var lastRun = busy.GetProperty("sections")[0].GetProperty("stages")[0].GetProperty("lastRun");
        lastRun.GetProperty("status").GetString().Should().Be("cancelled");
        lastRun.GetProperty("kind").GetString().Should().Be("discover");
        var day = busy.GetProperty("days").EnumerateArray().Single();
        Keys(day).Should().BeEquivalentTo("day", "runs", "failed", "newPosts");
        // The host's clock decides the day, so only its `YYYY-MM-DD` shape is fixed here.
        day.GetProperty("day").GetString().Should().MatchRegex(@"^\d{4}-\d{2}-\d{2}$");
        Keys(day.GetProperty("runs")).Should().BeEquivalentTo("discover", "harvest");
        day.GetProperty("runs").GetProperty("harvest").GetInt32().Should().Be(1);
        day.GetProperty("failed").GetInt32().Should().Be(0);
        day.GetProperty("newPosts").GetInt32().Should().Be(1);

        await ExpectAsync(admin.GetAsync($"/api/sources/{Guid.NewGuid()}/summary"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TenantKey_ShouldReadOnlyItsOwnSourcesSummary_WithPipelinesRead()
    {
        using var admin = fixture.CreateClient(HarvestApiFixture.OperatorKey);
        var own = await LaneAsync(admin);
        var other = await LaneAsync(admin);
        using var client = fixture.CreateClient(await KeyAsync(admin, own.TenantId, "pipelines:read"));
        using var narrow = fixture.CreateClient(await KeyAsync(admin, own.TenantId, "posts:read"));

        await ExpectAsync(client.GetAsync($"/api/sources/{own.SourceId}/summary"), HttpStatusCode.OK);
        await ExpectAsync(client.GetAsync($"/api/sources/{other.SourceId}/summary"), HttpStatusCode.NotFound);
        await ExpectAsync(narrow.GetAsync($"/api/sources/{own.SourceId}/summary"), HttpStatusCode.Forbidden);
    }

    private static async Task<Lane> LaneAsync(HttpClient client)
    {
        var tenant = await DataAsync(await client.PostAsync("/api/tenants", Json(new { slug = "summary-" + Unique(), name = "Summary" })));
        var tenantId = tenant.GetProperty("id").GetString()!;
        var container = await DataAsync(await client.PostAsync("/api/containers", Json(new { kind = "private", tenantId })));
        var containerId = container.GetProperty("id").GetString()!;
        var host = "www." + Unique() + ".example";
        var source = await DataAsync(await client.PostAsync("/api/sources", Json(new
        {
            containerId, family = "site", handle = host, coverage = "whole", completeness = "complete", posture = "ownFetch",
        })));
        var sourceId = source.GetProperty("id").GetString()!;
        var pipeline = await DataAsync(await client.PostAsync("/api/pipelines", Json(new
        {
            containerId, sourceId, name = "Whole site",
            schedules = new object[] { new { kind = "harvest", mode = "interval", every = "PT1H", stage = new { batchSize = 50 } } },
        })));

        return new Lane(tenantId, containerId, sourceId, pipeline.GetProperty("id").GetString()!, host);
    }

    private static async Task<string> KeyAsync(HttpClient client, string tenant, params string[] scopes)
    {
        var issued = await DataAsync(await client.PostAsync($"/api/tenants/{tenant}/api-keys", Json(new { name = "summary", scopes })));

        return issued.GetProperty("secret").GetString()!;
    }

    private static async Task CaptureAsync(HttpClient client, Lane lane, string title)
    {
        var url = $"https://{lane.Host}/{Unique()}";
        await DataAsync(await client.PostAsync("/api/posts/captures", Json(new
        {
            containerId = lane.ContainerId, sourceId = lane.SourceId,
            capture = new
            {
                externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = DateTimeOffset.UtcNow,
                body = Convert.ToBase64String(Encoding.UTF8.GetBytes(title)), contentProjection = title, contentType = "text/plain",
            },
            envelope = new
            {
                schema = "wow2.post.v1", kind = "event", title, text = title, media = Array.Empty<object>(),
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1" },
            },
        })));
    }

    private static IEnumerable<string> Keys(JsonElement value) => value.EnumerateObject().Select(property => property.Name);

    private static StringContent Json(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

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

    private sealed record Lane(string TenantId, string ContainerId, string SourceId, string PipelineId, string Host);
}
