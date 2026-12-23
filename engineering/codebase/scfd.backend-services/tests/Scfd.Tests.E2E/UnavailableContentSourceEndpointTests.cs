using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace Scfd.Tests.E2E;

/// <summary>What the API answers for a source whose package its host did not load.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class UnavailableContentSourceEndpointTests(ScfdApiFixture fixture)
{
    private static readonly string[] StartedKinds = ["capture", "postPreviewCapture", "postFollowUpCapture", "postContentProcessing", "refresh", "check"];

    [Fact]
    public async Task Api_ShouldRefuseEveryRunAndPromiseNone_UntilTheHostLoadsTheSourceAgain()
    {
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var contentSourceId = await fixture.DeclareContentSourceAsync("www." + Guid.NewGuid().ToString("N")[..12] + ".example");
        var pipelineId = (await DataAsync(await admin.PostAsJsonAsync("/api/pipelines", new
        {
            contentSourceId, name = "Whole site",
            schedules = new[] { new { type = "postFollowUpCapture", modeType = "interval", every = "PT1H", stage = new { batchSize = 50 } } },
        }))).GetProperty("id").GetString()!;
        var id = Guid.Parse(contentSourceId);
        var eligible = fixture.Host.Services.GetRequiredService<EligibleContentSources>();
        eligible.Publish([.. eligible.Ids.Where(other => other != id)]);

        var overview = await OverviewAsync(admin, contentSourceId);

        overview.GetProperty("isAvailable").GetBoolean().Should().BeFalse();
        overview.GetProperty("status").GetString().Should().Be("idle");
        var section = overview.GetProperty("sections").EnumerateArray().Single();
        section.GetProperty("isCollecting").GetBoolean().Should().BeFalse();
        section.TryGetProperty("postFollowUpCaptureType", out _).Should().BeFalse();
        section.TryGetProperty("nextDueAt", out _).Should().BeFalse();
        (await DataAsync(await admin.GetAsync($"/api/pipelines/{pipelineId}/stages"))).EnumerateArray()
            .Should().HaveCount(3).And.OnlyContain(stage => !stage.GetProperty("isAvailable").GetBoolean());
        (await DataAsync(await admin.GetAsync($"/api/content-sources/{contentSourceId}/posts"))).GetArrayLength().Should().Be(0);

        foreach (var kind in StartedKinds)
        {
            using var refused = await admin.PostAsJsonAsync("/api/runs", new { pipelineId, type = kind });

            var body = await refused.Content.ReadAsStringAsync();
            refused.StatusCode.Should().Be(HttpStatusCode.Conflict, body);
            body.Should().Contain("This host has not loaded the package of the source.");
        }

        using var paused = await admin.PostAsJsonAsync($"/api/pipelines/{pipelineId}/pause", new { isPaused = true });
        paused.StatusCode.Should().Be(HttpStatusCode.OK, await paused.Content.ReadAsStringAsync());
        using var resumed = await admin.PostAsJsonAsync($"/api/pipelines/{pipelineId}/pause", new { isPaused = false });
        resumed.StatusCode.Should().Be(HttpStatusCode.OK, await resumed.Content.ReadAsStringAsync());

        fixture.Host.Services.MakeContentSourceEligible(id);

        (await OverviewAsync(admin, contentSourceId)).GetProperty("isAvailable").GetBoolean().Should().BeTrue();
        using var started = await admin.PostAsJsonAsync("/api/runs", new { pipelineId, type = "postFollowUpCapture" });
        started.StatusCode.Should().Be(HttpStatusCode.Accepted, await started.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> OverviewAsync(HttpClient client, string contentSourceId) =>
        (await DataAsync(await client.GetAsync("/api/content-sources/overview"))).EnumerateArray()
            .Single(source => source.GetProperty("contentSourceId").GetString() == contentSourceId);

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
}
