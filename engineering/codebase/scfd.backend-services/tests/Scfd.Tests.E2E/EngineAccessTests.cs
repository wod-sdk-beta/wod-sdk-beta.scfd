using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>Checks engine, post and delivery isolation through the real API with background fetching off.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class EngineAccessTests(ScfdApiFixture fixture)
{
    private static readonly string[] TenantScopes =
    ["pipelines:read", "pipelines:run", "pipelines:manage", "posts:read", "subscriptions:manage", "events:read"];

    [Theory]
    [InlineData("GET", "/api/runs?pipelineId=00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/runs")]
    [InlineData("GET", "/api/runs/00000000-0000-0000-0000-000000000001/steps")]
    [InlineData("POST", "/api/runs")]
    [InlineData("GET", "/api/posts")]
    [InlineData("GET", "/api/hosts")]
    [InlineData("POST", "/api/subscriptions")]
    [InlineData("GET", "/api/subscriptions/00000000-0000-0000-0000-000000000001/events")]
    public async Task EngineRoutes_ShouldRequireAnAuthenticatedApiKey(string method, string path)
    {
        using var client = fixture.CreateClient();
        await ExpectAsync(method == "POST" ? PostAsync(client, path, new { }) : client.GetAsync(path), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Runs_ShouldShowATenantTheSharedPoolsRunsAndHosts_AndLeaveTheirControlsToTheOperator()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, TenantScopes));
        var edit = new { name = "Saved search", scope = new { url = $"https://{own.Host}/search?q=fashion" }, schedules = Array.Empty<object>() };
        await ExpectAsync(client.PutAsJsonAsync($"/api/pipelines/{own.PipelineId}", edit), HttpStatusCode.Forbidden);
        await ExpectAsync(operatorClient.PutAsJsonAsync($"/api/pipelines/{own.PipelineId}", edit), HttpStatusCode.OK);
        await ExpectAsync(PostAsync(client, "/api/runs", new { pipelineId = own.PipelineId }), HttpStatusCode.Forbidden);
        var ownRun = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = own.PipelineId }));
        var otherRun = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = other.PipelineId }));
        var ownRunId = ownRun.GetProperty("id").GetString();
        var otherRunId = otherRun.GetProperty("id").GetString();

        await ExpectAsync(client.GetAsync($"/api/runs/{ownRunId}"), HttpStatusCode.OK);
        await ExpectAsync(client.GetAsync($"/api/runs?pipelineId={own.PipelineId}"), HttpStatusCode.OK);
        var hosts = await DataAsync(await client.GetAsync($"/api/hosts"));

        hosts.EnumerateArray().Select(host => host.GetProperty("hostKey").GetString()).Should().Contain(own.Host);

        // One shared pool: a run another lane started is the same pool's run, so a reader sees it too.
        await ExpectAsync(client.GetAsync($"/api/runs/{otherRunId}"), HttpStatusCode.OK);
        var pool = await DataAsync(await client.GetAsync("/api/runs"));
        var both = await DataAsync(await client.GetAsync($"/api/runs?pipelineId={own.PipelineId}&pipelineId={other.PipelineId}"));

        pool.EnumerateArray().Select(run => run.GetProperty("id").GetString()).Should().Contain([ownRunId, otherRunId]);
        both.EnumerateArray().Select(run => run.GetProperty("id").GetString()).Should().BeEquivalentTo([ownRunId, otherRunId]);
        var foreignAfter = await DataAsync(await operatorClient.GetAsync($"/api/runs/{otherRunId}"));

        foreignAfter.GetProperty("status").GetString().Should().Be("queued");

        await ExpectAsync(PostAsync(client, $"/api/runs/{ownRunId}/cancel", new { }), HttpStatusCode.Forbidden);
        var cancelled = await DataAsync(await PostAsync(operatorClient, $"/api/runs/{ownRunId}/cancel", new { }));

        cancelled.GetProperty("status").GetString().Should().Be("cancelled");

        await ExpectAsync(PostAsync(client, $"/api/pipelines/{own.PipelineId}/pause", new { isPaused = true }), HttpStatusCode.Forbidden);
        var paused = await DataAsync(await PostAsync(operatorClient, $"/api/pipelines/{own.PipelineId}/pause", new { isPaused = true }));

        paused.GetProperty("status").GetString().Should().Be("paused");
    }

    [Fact]
    public async Task StageSettings_ShouldBeTheOperatorsToWrite_OnBothRoutes()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await LaneAsync(operatorClient);
        using var manager = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, "pipelines:read", "pipelines:manage"));
        using var runner = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, "pipelines:read", "pipelines:run"));
        var cases = new[]
        {
            (Client: operatorClient, Batch: 5, Status: HttpStatusCode.OK),
            (Client: manager, Batch: 6, Status: HttpStatusCode.Forbidden),
            (Client: runner, Batch: 7, Status: HttpStatusCode.Forbidden),
        };

        foreach (var (client, batch, status) in cases)
        {
            var stage = new { type = "postContentProcessing", modeType = "manual", timeZone = "Asia/Tashkent", stage = new { batchSize = batch } };
            await ExpectAsync(client.PutAsJsonAsync($"/api/pipelines/{lane.PipelineId}/stages", stage), status);
            await ExpectAsync(client.PutAsJsonAsync($"/api/pipelines/{lane.PipelineId}", new
            {
                name = "Staged section", scope = new { }, schedules = new[] { stage },
            }), status);
        }

        var stages = await DataAsync(await runner.GetAsync($"/api/pipelines/{lane.PipelineId}/stages"));

        stages.EnumerateArray().Single(item => item.GetProperty("type").GetString() == "postContentProcessing")
            .GetProperty("options").GetProperty("batchSize").GetInt32().Should().Be(5, "a refused caller changed nothing");
    }

    [Fact]
    public async Task StageGapAndParallelFetches_ShouldBeTheOperatorsToSet_OnEveryRouteThatWritesAStage()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await LaneAsync(operatorClient);
        using var tenant = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, "pipelines:read", "pipelines:manage"));

        object Stage(
            string kind,
            int batch,
            int? gapMs = null,
            int? parallel = null,
            string? walk = null)
        {
            return new
            {
                type = kind, modeType = "manual", timeZone = "Asia/Tashkent", stage = new { batchSize = batch, gapMs, parallel, walkType = walk },
            };
        }

        async Task<JsonElement> OptionsAsync(string kind)
        {
            return (await DataAsync(await tenant.GetAsync($"/api/pipelines/{lane.PipelineId}/stages")))
                .EnumerateArray().Single(item => item.GetProperty("type").GetString() == kind).GetProperty("options");
        }

        Task<HttpResponseMessage> Edit(HttpClient client, params object[] schedules)
        {
            return client.PutAsJsonAsync($"/api/pipelines/{lane.PipelineId}", new
            {
                name = "Tuned section", scope = new { }, schedules,
            });
        }

        string stages = $"/api/pipelines/{lane.PipelineId}/stages";

        // A tenant that sends a gap or parallel fetches is refused on both routes, and nothing is saved.
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 5, gapMs: 250)), HttpStatusCode.Forbidden);
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 5, parallel: 4)), HttpStatusCode.Forbidden);
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postPreviewCapture", 5, gapMs: 100)), HttpStatusCode.Forbidden);
        await ExpectAsync(Edit(tenant, Stage("postFollowUpCapture", 5, parallel: 4)), HttpStatusCode.Forbidden);
        await ExpectAsync(Edit(tenant, Stage("postFollowUpCapture", 5, gapMs: 250, parallel: 4)), HttpStatusCode.Forbidden);

        static bool Has(JsonElement options, string name)
        {
            return options.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null;
        }

        Has(await OptionsAsync("postFollowUpCapture"), "gapMs").Should().BeFalse();
        Has(await OptionsAsync("postFollowUpCapture"), "parallel").Should().BeFalse();
        Has(await OptionsAsync("postPreviewCapture"), "gapMs").Should().BeFalse();

        // The operator sets them, with the walk.
        await ExpectAsync(operatorClient.PutAsJsonAsync(stages, Stage("postPreviewCapture", 5, walk: "full")), HttpStatusCode.OK);

        (await OptionsAsync("postPreviewCapture")).GetProperty("walkType").GetString().Should().Be("full");

        await ExpectAsync(operatorClient.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 5, gapMs: 250, parallel: 4)), HttpStatusCode.OK);
        var tuned = await OptionsAsync("postFollowUpCapture");

        tuned.GetProperty("gapMs").GetInt32().Should().Be(250);
        tuned.GetProperty("parallel").GetInt32().Should().Be(4);

        // A tenant save is refused whether it keeps, drops or changes the stored values.
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 9, gapMs: 250, parallel: 4)), HttpStatusCode.Forbidden);
        await ExpectAsync(Edit(tenant, Stage("postFollowUpCapture", 9, gapMs: 250, parallel: 4)), HttpStatusCode.Forbidden);
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 9)), HttpStatusCode.Forbidden);
        await ExpectAsync(tenant.PutAsJsonAsync(stages, Stage("postFollowUpCapture", 9, gapMs: 250, parallel: 5)), HttpStatusCode.Forbidden);
        var kept = await OptionsAsync("postFollowUpCapture");

        kept.GetProperty("batchSize").GetInt32().Should().Be(5);
        kept.GetProperty("gapMs").GetInt32().Should().Be(250);
        kept.GetProperty("parallel").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task TenantKey_ShouldBeForbidden_WhenItChangesOrRunsAPoolPipeline()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await LaneAsync(operatorClient);
        using var tenant = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, TenantScopes));
        var queued = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = lane.PipelineId }));
        var run = $"/api/runs/{queued.GetProperty("id").GetString()}";
        var pipeline = $"/api/pipelines/{lane.PipelineId}";
        var update = new { name = "Taken", scope = new { }, schedules = Array.Empty<object>() };
        var stage = new { type = "postContentProcessing", modeType = "manual", timeZone = "Asia/Tashkent", stage = new { batchSize = 5 } };
        (string Route, Func<HttpClient, Task<HttpResponseMessage>> Send, HttpStatusCode Allowed)[] writes =
        [
            ("update", client => client.PutAsJsonAsync(pipeline, update), HttpStatusCode.OK),
            ("stages", client => client.PutAsJsonAsync($"{pipeline}/stages", stage), HttpStatusCode.OK),
            ("cancel", client => PostAsync(client, $"{run}/cancel", new { }), HttpStatusCode.OK),
            ("start", client => PostAsync(client, "/api/runs", new { pipelineId = lane.PipelineId }), HttpStatusCode.Accepted),
            ("pause", client => PostAsync(client, $"{pipeline}/pause", new { isPaused = true }), HttpStatusCode.OK),
        ];
        var refused = new Dictionary<string, HttpStatusCode>();

        foreach (var write in writes)
        {
            using var response = await write.Send(tenant);
            refused[write.Route] = response.StatusCode;
        }

        refused.Should().OnlyContain(answer => answer.Value == HttpStatusCode.Forbidden);
        var stored = await DataAsync(await operatorClient.GetAsync(pipeline));
        stored.GetProperty("status").GetString().Should().Be("active", "a refused caller changed nothing");
        (stored.TryGetProperty("name", out var name) ? name.GetString() : null).Should().NotBe("Taken");
        (await DataAsync(await operatorClient.GetAsync(run))).GetProperty("status").GetString().Should().Be("queued");

        foreach (var write in writes)
            await ExpectAsync(write.Send(operatorClient), write.Allowed);
    }

    [Fact]
    public async Task RunAudit_ShouldReportEachAttemptWithHttpStatusAndRetryTime()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await LaneAsync(operatorClient);
        using var tenantClient = fixture.CreateClient(await KeyAsync(operatorClient, lane.TenantId, "pipelines:read"));
        var run = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = lane.PipelineId }));
        var runId = run.GetProperty("id").GetGuid();
        var firstStartedAt = run.GetProperty("queuedAtUtc").GetDateTimeOffset();
        var retryAt = firstStartedAt.AddMinutes(5);
        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var seed = new NpgsqlCommand("""
            INSERT INTO scfd.step_attempts
                (run_id,work_item_id,attempt,started_at,finished_at,outcome,retry_at,http_status)
            SELECT work.run_id,work.id,attempt.number,attempt.started_at,attempt.started_at + interval '1 second',
                attempt.outcome,attempt.retry_at,attempt.http_status
            FROM scfd.work_item work
            CROSS JOIN (VALUES (1,@started,'rate_limited',@retry,429), (2,@retry,'ok',NULL,200))
                AS attempt(number,started_at,outcome,retry_at,http_status)
            WHERE work.run_id=@run
            """, connection);
        seed.Parameters.AddWithValue("run", runId);
        seed.Parameters.AddWithValue("started", firstStartedAt);
        seed.Parameters.AddWithValue("retry", retryAt);
        (await seed.ExecuteNonQueryAsync()).Should().Be(2);

        var rows = (await DataAsync(await tenantClient.GetAsync($"/api/runs/{runId}/audit"))).EnumerateArray().ToArray();

        rows.Select(row => row.GetProperty("attempt").GetInt32()).Should().Equal(1, 2);
        rows.Select(row => row.GetProperty("httpStatus").GetInt32()).Should().Equal(429, 200);
        rows.Select(row => row.GetProperty("outcomeType").GetString()).Should().Equal("rateLimited", "ok");
        rows[0].GetProperty("retryAtUtc").GetDateTimeOffset().Should().Be(retryAt);
        rows[0].GetProperty("workItemId").GetGuid().Should().Be(rows[1].GetProperty("workItemId").GetGuid());
    }

    [Fact]
    public async Task RunAudit_ShouldServeAnExistingRunToAnyReaderOfThePool()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var caller = await LaneAsync(operatorClient);
        var owner = await LaneAsync(operatorClient);
        using var tenantClient = fixture.CreateClient(await KeyAsync(operatorClient, caller.TenantId, "pipelines:read"));
        var run = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = owner.PipelineId }));
        var audit = $"/api/runs/{run.GetProperty("id").GetGuid()}/audit";

        await ExpectAsync(operatorClient.GetAsync(audit), HttpStatusCode.OK);
        await ExpectAsync(tenantClient.GetAsync(audit), HttpStatusCode.OK);
    }

    [Fact]
    public async Task RunSteps_ShouldSumEachStepForAnyReaderOfThePool_AndOmitWhatIsNotKnown()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var caller = await LaneAsync(operatorClient);
        var owner = await LaneAsync(operatorClient);
        using var tenantClient = fixture.CreateClient(await KeyAsync(operatorClient, caller.TenantId, "pipelines:read"));
        var run = await DataAsync(await PostAsync(operatorClient, "/api/runs", new { pipelineId = owner.PipelineId }));
        var runId = run.GetProperty("id").GetGuid();
        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var seed = new NpgsqlCommand("""
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,operations)
            SELECT run_id,id,1,'2026-10-27T09:00:00Z','[
                {"key":"fetch","startedAtUtc":"2026-10-27T09:00:00+00:00","finishedAtUtc":"2026-10-27T09:00:01.5+00:00",
                    "result":{"status":"completed","output":1}},
                {"key":"parse-response","startedAtUtc":"2026-10-27T09:00:02+00:00"}]'::jsonb
            FROM scfd.work_item WHERE run_id=@run
            """, connection);
        seed.Parameters.AddWithValue("run", runId);
        (await seed.ExecuteNonQueryAsync()).Should().Be(1);

        var rows = (await DataAsync(await tenantClient.GetAsync($"/api/runs/{runId}/steps"))).EnumerateArray().ToArray();

        rows.Select(row => row.GetProperty("key").GetString()).Should().Equal("fetch", "parse-response");
        rows[0].EnumerateObject().Select(member => member.Name).Should().BeEquivalentTo(
            "key", "completed", "failed", "skipped", "running", "interrupted", "output", "elapsed", "startedAtUtc", "finishedAtUtc");
        rows[1].EnumerateObject().Select(member => member.Name).Should().BeEquivalentTo(
            "key", "completed", "failed", "skipped", "running", "interrupted", "elapsed", "startedAtUtc");
        rows[0].GetProperty("completed").GetInt32().Should().Be(1);
        rows[0].GetProperty("output").GetInt64().Should().Be(1);
        rows[0].GetProperty("elapsed").GetString().Should().Be("PT1.5S");
        rows[0].GetProperty("finishedAtUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 10, 27, 9, 0, 1, 500, TimeSpan.Zero));
        rows[1].GetProperty("running").GetInt32().Should().Be(1);
        rows[1].GetProperty("elapsed").GetString().Should().Be("PT0S");
        // Who may not see the audit gets the same answer here: an unknown run is missing on both.
        var unknown = Guid.NewGuid();
        await ExpectAsync(tenantClient.GetAsync($"/api/runs/{unknown}/audit"), HttpStatusCode.NotFound);
        await ExpectAsync(tenantClient.GetAsync($"/api/runs/{unknown}/steps"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Posts_ShouldBeReadableByATenantKey_AndKeepIngestionOperatorOnly()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        var ownPost = await CaptureAsync(operatorClient, own, "Own fixture");
        var otherPost = await CaptureAsync(operatorClient, other, "Other fixture");
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, TenantScopes));

        var posts = await DataAsync(await client.GetAsync($"/api/posts"));

        posts.EnumerateArray().Select(post => post.GetProperty("id").GetString()).Should().Contain([ownPost, otherPost]);

        await ExpectAsync(client.GetAsync($"/api/posts/{ownPost}"), HttpStatusCode.OK);
        await ExpectAsync(client.GetAsync($"/api/posts/{otherPost}"), HttpStatusCode.OK);
        await ExpectAsync(PostAsync(client, "/api/posts/captures", new { }), HttpStatusCode.Forbidden);
        await ExpectAsync(PostAsync(client, "/api/posts/observations", new { }), HttpStatusCode.Forbidden);
        await ExpectAsync(PostAsync(client, "/api/post-merges", new { }), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Subscriptions_ShouldBindTheCallerToItsOwnTenantAndCursor()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, TenantScopes));
        var ownSubscription = await DataAsync(await PostAsync(client, "/api/subscriptions", Subscription(own)));
        var otherSubscription = await DataAsync(await PostAsync(operatorClient, "/api/subscriptions", Subscription(other)));
        var ownId = ownSubscription.GetProperty("id").GetString();
        var foreignId = otherSubscription.GetProperty("id").GetString();

        await ExpectAsync(PostAsync(client, "/api/subscriptions", Subscription(other)), HttpStatusCode.NotFound);
        await ExpectAsync(client.GetAsync($"/api/subscriptions/{foreignId}"), HttpStatusCode.NotFound);
        await ExpectAsync(client.GetAsync($"/api/subscriptions/{foreignId}/events"), HttpStatusCode.NotFound);
        await ExpectAsync(client.GetAsync($"/api/subscriptions?tenantId={other.TenantId}"), HttpStatusCode.NotFound);
        await ExpectAsync(client.GetAsync($"/api/subscriptions/{ownId}"), HttpStatusCode.OK);
        var page = await DataAsync(await client.GetAsync($"/api/subscriptions/{ownId}/events"));

        page.GetProperty("data").GetArrayLength().Should().Be(0);
        page.GetProperty("next").GetString().Should().NotBeNullOrEmpty();

        var listed = await DataAsync(await client.GetAsync("/api/subscriptions"));

        listed.EnumerateArray().Select(subscription => subscription.GetProperty("id").GetString()).Should().Contain(ownId).And.NotContain(foreignId);
    }

    [Fact]
    public async Task Subscriptions_ShouldMarkTheTenantsReads_AndNeverTheOperators()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "events:read"));
        var path = $"/api/subscriptions/{(await DataAsync(await PostAsync(operatorClient, "/api/subscriptions", Subscription(own)))).GetProperty("id").GetString()}";

        await ExpectAsync(operatorClient.GetAsync($"{path}/events"), HttpStatusCode.OK);
        (await DataAsync(await client.GetAsync(path))).TryGetProperty("lastReadAtUtc", out _).Should().BeFalse("an operator only looked");
        await ExpectAsync(client.GetAsync($"{path}/events"), HttpStatusCode.OK);
        var read = await DataAsync(await operatorClient.GetAsync(path));

        read.GetProperty("lastReadAtUtc").GetDateTimeOffset().Should().BeOnOrAfter(ScfdApiFixture.StartsAt.ToMicroseconds());
        read.GetProperty("pending").GetInt32().Should().Be(0);
        read.GetProperty("hasMorePending").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Subscriptions_ShouldListTheTenantsOwnByCatalog_WhenAKeyOnlyReadsEvents()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "events:read"));

        async Task<string> SubscribeAsync(Lane lane, string catalog)
        {
            return (await DataAsync(await PostAsync(operatorClient, "/api/subscriptions", new
            {
                tenantId = lane.TenantId, pipelineId = lane.PipelineId, backfillModeType = "none", context = new { catalog },
            }))).GetProperty("id").GetString()!;
        }

        async Task<string?[]> GetAllAsync(string query)
        {
            return [.. (await DataAsync(await client.GetAsync("/api/subscriptions" + query))).EnumerateArray().Select(row => row.GetProperty("id").GetString())];
        }

        var fashion = await SubscribeAsync(own, "fashion");
        var music = await SubscribeAsync(own, "music");
        await SubscribeAsync(other, "fashion");

        (await GetAllAsync("")).Should().BeEquivalentTo([fashion, music], "created at one time of the test clock, they come in any order");
        (await GetAllAsync($"?tenantId={own.TenantId}&context.catalog=fashion")).Should().Equal(fashion);
        (await GetAllAsync("?context.catalog=Fashion")).Should().BeEmpty();
        await ExpectAsync(client.GetAsync($"/api/subscriptions?tenantId={other.TenantId}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Subscriptions_ShouldRefuseAnotherTenantsStateAndSelectorWrite_AndLeaveItUnchanged()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        var other = await LaneAsync(operatorClient);
        using var client = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, TenantScopes));
        var foreign = await DataAsync(await PostAsync(operatorClient, "/api/subscriptions", new
        {
            tenantId = other.TenantId, name = "another-tenants-events", backfillModeType = "none",
            selector = new { subjectTypes = new[] { "event" } },
        }));
        var path = $"/api/subscriptions/{foreign.GetProperty("id").GetString()}";
        var change = new { selector = new { subjectTypes = new[] { "listing" } } };

        await ExpectAsync(client.PutAsJsonAsync($"{path}/state", new { status = "archived" }), HttpStatusCode.NotFound);
        await ExpectAsync(client.PutAsJsonAsync($"{path}/selector", change), HttpStatusCode.NotFound);
        var kept = await DataAsync(await operatorClient.GetAsync(path));

        kept.GetProperty("status").GetString().Should().Be("active");
        kept.GetProperty("selectorVersion").GetInt32().Should().Be(1);

        // The operator's same two writes apply, so the refusals above were about the tenant.
        await ExpectAsync(operatorClient.PutAsJsonAsync($"{path}/selector", change), HttpStatusCode.OK);
        await ExpectAsync(operatorClient.PutAsJsonAsync($"{path}/state", new { status = "archived" }), HttpStatusCode.OK);
    }

    [Fact]
    public async Task Keys_ShouldRequireEachEngineRouteScope()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient);
        using var reader = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "posts:read"));

        await ExpectAsync(reader.GetAsync($"/api/posts"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/runs?pipelineId={own.PipelineId}"), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync("/api/runs"), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync($"/api/runs/{Guid.NewGuid()}/steps"), HttpStatusCode.Forbidden);
        await ExpectAsync(PostAsync(reader, "/api/runs", new { pipelineId = own.PipelineId }), HttpStatusCode.Forbidden);
        await ExpectAsync(PostAsync(reader, $"/api/pipelines/{own.PipelineId}/pause", new { isPaused = true }), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync($"/api/hosts"), HttpStatusCode.Forbidden);
        await ExpectAsync(PostAsync(reader, "/api/subscriptions", Subscription(own)), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync("/api/subscriptions"), HttpStatusCode.Forbidden);
        await ExpectAsync(reader.GetAsync($"/api/subscriptions/{Guid.NewGuid()}/events"), HttpStatusCode.Forbidden);
    }

    private async Task<Lane> LaneAsync(HttpClient client)
    {
        var tenant = await DataAsync(await PostAsync(client, "/api/tenants", new { slug = "access-" + Unique(), name = "Fixture tenant" }));
        var tenantId = tenant.GetProperty("id").GetString()!;

        return await PipelineAsync(client, tenantId);
    }

    private async Task<Lane> PipelineAsync(HttpClient client, string tenantId)
    {
        var host = "access-" + Unique() + ".example";
        var contentSourceId = await fixture.DeclareContentSourceAsync(host);
        var pipeline = await DataAsync(await PostAsync(client, "/api/pipelines", new { contentSourceId }));

        return new(tenantId, contentSourceId, pipeline.GetProperty("id").GetString()!, host);
    }

    private static async Task<string> KeyAsync(
        HttpClient client,
        string tenant,
        params string[] scopes)
    {
        var issued = await DataAsync(await PostAsync(client, $"/api/tenants/{tenant}/api-keys", new { name = "access-fixture", scopes }));

        return issued.GetProperty("secret").GetString()!;
    }

    private static async Task<string> CaptureAsync(
        HttpClient client,
        Lane lane,
        string title)
    {
        var url = "https://" + lane.Host + "/event";
        var result = await DataAsync(await PostAsync(client, "/api/posts/captures", new
        {
            contentSourceId = lane.ContentSourceId,
            capture = new
            {
                externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = ScfdApiFixture.StartsAt,
                body = Convert.ToBase64String(Encoding.UTF8.GetBytes(title)), contentProjection = title, contentType = "text/plain",
            },
            envelope = new
            {
                schema = "wod.post.v1", type = "event", title, text = title,
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1", tiersRun = new[] { "deterministic", "rules" } },
            },
        }));

        return result.GetProperty("post").GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task Capture_ShouldRefuseACommaCombinedListingValue_AndStoreNothing()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await LaneAsync(client);
        var url = "https://" + lane.Host + "/listing";

        object Request(string period)
        {
            return new
            {
                contentSourceId = lane.ContentSourceId,
                capture = new
                {
                    externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = ScfdApiFixture.StartsAt,
                    body = Convert.ToBase64String("flat"u8), contentProjection = "flat", contentType = "text/plain",
                },
                envelope = new
                {
                    schema = "wod.post.v1", type = "event", title = "Flat", text = "Flat",
                    extraction = new { normVersion = "norm@1", rulesVersion = "rules@1", tiersRun = new[] { "deterministic", "rules" } },
                    extras = new { listing = new { offers = new[] { new { periodType = period } } } },
                },
            };
        }

        await ExpectAsync(PostAsync(client, "/api/posts/captures", Request("month,year")), HttpStatusCode.BadRequest);

        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var count = new NpgsqlCommand("SELECT count(*) FROM scfd.captures WHERE request_url=@url", connection);
        count.Parameters.AddWithValue("url", url);
        (await count.ExecuteScalarAsync()).Should().Be(0L);

        // The same capture with one value is stored, so the refusal above was the comma.
        await DataAsync(await PostAsync(client, "/api/posts/captures", Request("month")));
        (await count.ExecuteScalarAsync()).Should().Be(1L);
    }

    private static object Subscription(Lane lane)
    {
        return new
        { tenantId = lane.TenantId, pipelineId = lane.PipelineId, backfillModeType = "none" };
    }

    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        object body)
    {
        return await client.PostAsync(path, new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
    }

    private static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    private sealed record Lane(
        string TenantId,
        string ContentSourceId,
        string PipelineId,
        string Host);
}
