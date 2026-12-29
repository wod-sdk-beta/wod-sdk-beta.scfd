using System.Net;
using AwesomeAssertions;

namespace Scfd.Tests.E2E;

/// <summary>The delivery requests: a subscription, its preview, its selector, its state and its pull.</summary>
public sealed partial class RequestValidationTests
{
    private const string Subscriptions = "/api/subscriptions";

    [Fact]
    public async Task Subscription_ShouldNameEachField_WhenItsBodyIsNotValid()
    {
        var tenant = await TenantAsync();
        var channel = $"\"tenantId\":\"{tenant}\",\"pipelineId\":\"{Guid.NewGuid()}\"";

        await RefusesAsync(HttpMethod.Post, Subscriptions, $$"""{"tenantId":"{{tenant}}"}""", "pipelineId subscriptions.pipeline_required", "");
        await RefusesAsync(HttpMethod.Post, Subscriptions, "{" + channel + ""","name":"x","schema":"wod.post.v2","backfillModeType":"since"}""",
            "name subscriptions.name_without_selector|backfillSinceUtc subscriptions.backfill_bound_mismatch|schema subscriptions.schema_unknown",
            "PostSchema=wod.post.v1", at: 2);
        await RefusesAsync(HttpMethod.Post, Subscriptions, "{" + channel + ""","context":{"k":"a\u0000"},"filterKey":"nobody"}""",
            "context[k] StorableTextValidator|filterKey subscriptions.filter_unknown", "");
        await RefusesAsync(HttpMethod.Post, Subscriptions,
            $$$"""{"tenantId":"{{{tenant}}}","name":"Bad Name","selector":{"domains":[{"key":"sports","except":["style/a"]}],"excludeDomains":["a//b"]}}""",
            "name subscriptions.name_malformed|selector.domains[0].except[0] selectors.exception_outside_domain|selector.excludeDomains[0] selectors.excluded_domain_malformed",
            "DomainKey=sports", at: 1);
    }

    [Fact]
    public async Task SubscriptionPreview_ShouldNameEachField_WhenItsBodyIsNotValid()
    {
        var tenant = await TenantAsync();

        await RefusesAsync(HttpMethod.Post, Subscriptions + "/preview", $$"""{"tenantId":"{{tenant}}","selector":{},"samples":51,"schema":"x"}""",
            "samples subscriptions.samples_out_of_range|schema subscriptions.schema_unknown", "To=50");
        await RefusesAsync(HttpMethod.Post, Subscriptions + "/preview",
            $$"""{"tenantId":"{{tenant}}","selector":{"topics":["runway","a b"]},"sinceUtc":"2000-01-01T00:00:00Z"}""",
            "selector.topics[1] selectors.topic_malformed|sinceUtc subscriptions.preview_window_too_old", "MaxDays=365", at: 1);
    }

    [Fact]
    public async Task SubscriptionParts_ShouldNameTheirFields_AfterTheSubscriptionIsFound()
    {
        var tenant = await TenantAsync();
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var declared = await client.PostAsync(Subscriptions, Json($$$"""{"tenantId":"{{{tenant}}}","name":"fields","selector":{}}"""));
        var path = Subscriptions + "/" + (await Shared.ApiResponses.DataAsync(declared)).GetProperty("id").GetString();

        // The host names the changer from the key, so the body's updatedBy is replaced before any rule reads it.
        await RefusesAsync(HttpMethod.Put, path + "/selector",
            $$"""{"selector":{"topics":["a b"]},"updatedBy":"{{new string('u', 201)}}","windowSinceUtc":"2999-01-01T00:00:00Z"}""",
            "selector.topics[0] selectors.topic_malformed|windowSinceUtc subscriptions.window_in_future", "Topic=a b");
        // A state is read by name, so one the contract does not know never reaches subscriptions.state_unknown here.
        foreach (var language in Languages)
        {
            var state = (await ProblemAsync(HttpMethod.Put, path + "/state", """{"status":99}""", language)).GetProperty("errors")[0];
            state.GetProperty("property").GetString().Should().Be("status");
            state.GetProperty("code").GetString().Should().StartWith("request.value_");
        }
        await RefusesAsync(HttpMethod.Get, path + "/events?limit=501", null, "limit request.limit_out_of_range", "To=500");
        await RefusesAsync(HttpMethod.Get, path + "/events?cursor=elsewhere", null, "cursor subscriptions.cursor_invalid", "");

        using var unknown = await client.PutAsync(Subscriptions + "/" + Guid.NewGuid() + "/selector", Json("""{"selector":{"topics":["a b"]}}"""));
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound, "the target is looked for before its input is judged");
    }
}
