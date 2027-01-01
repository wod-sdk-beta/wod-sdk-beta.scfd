using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;

namespace Scfd.Tests.E2E;

/// <summary>The subject routes through the real API: <c>posts:read</c> gates them, each has its page shape.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class SubjectEndpointTests(ScfdApiFixture fixture)
{

    [Theory]
    [InlineData("/api/subjects?q=fashion")]
    [InlineData("/api/subjects/00000000-0000-0000-0000-000000000002")]
    [InlineData("/api/subjects/00000000-0000-0000-0000-000000000002/posts")]
    [InlineData("/api/subjects/calendar?from=2026-01-01&to=2026-12-31")]
    [InlineData("/api/subjects/events")]
    public async Task SubjectRoutes_ShouldRequireAKey_AndPostsRead(string path)
    {
        using var anonymous = fixture.CreateClient();
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await TenantAsync(operatorClient);
        using var runner = fixture.CreateClient(await KeyAsync(operatorClient, tenant, "pipelines:read", "events:read"));

        await ExpectAsync(anonymous.GetAsync(path), HttpStatusCode.Unauthorized);
        await ExpectAsync(runner.GetAsync(path), HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SubjectRoutes_ShouldServeEverySubject_ToAKeyWithTheReadScope()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await LaneAsync(operatorClient, await TenantAsync(operatorClient));
        var foreign = await LaneAsync(operatorClient, await TenantAsync(operatorClient));
        var ownSubject = await SeedAsync(operatorClient, own, "Visa Fashion Week Tashkent");
        var foreignSubject = await SeedAsync(operatorClient, foreign, "Visa Fashion Week Tashkent");
        using var reader = fixture.CreateClient(await KeyAsync(operatorClient, own.TenantId, "posts:read"));

        var hits = await ReadAsync(reader.GetAsync($"/api/subjects?q=Visa%20Fashion%20Week&type=event"));

        hits.GetProperty("data").EnumerateArray().Select(hit => hit.GetProperty("id").GetGuid()).Should().Contain(ownSubject.Id);
        hits.GetProperty("data")[0].GetProperty("years").EnumerateArray().Select(year => (year.GetProperty("year").GetInt32(), year.GetProperty("isPredicted").GetBoolean()))
            .Should().Equal((2025, false), (2026, true));

        var held = await ReadAsync(reader.GetAsync($"/api/subjects?q=Visa%20Fashion%20Week&year=2025"));
        held.GetProperty("data").EnumerateArray().Select(hit => hit.GetProperty("id").GetGuid()).Should().Contain(ownSubject.Id);
        var past = await ReadAsync(reader.GetAsync($"/api/subjects?q=Visa%20Fashion%20Week&year=2024"));
        past.GetProperty("data").GetArrayLength().Should().Be(0, "no run and no post falls in 2024");

        var listed = await ReadAsync(reader.GetAsync("/api/subjects?limit=1"));
        var next = await ReadAsync(reader.GetAsync($"/api/subjects?limit=1&cursor={Uri.EscapeDataString(listed.GetProperty("next").GetString()!)}"));

        listed.GetProperty("hasMore").GetBoolean().Should().BeTrue("two subjects are seeded");
        next.GetProperty("data")[0].GetProperty("id").GetGuid().Should().NotBe(listed.GetProperty("data")[0].GetProperty("id").GetGuid());

        var timeline = await ReadAsync(reader.GetAsync($"/api/subjects/{ownSubject.Id}"));

        timeline.GetProperty("name").GetString().Should().Be("Visa Fashion Week Tashkent");
        timeline.GetProperty("years")[0].GetProperty("occurrences")[0].GetProperty("place").GetProperty("city").GetString().Should().Be("Tashkent");

        var posts = await ReadAsync(reader.GetAsync($"/api/subjects/{ownSubject.Id}/posts?year=2025&limit=1"));

        posts.GetProperty("hasMore").GetBoolean().Should().BeFalse();
        var post = posts.GetProperty("data").EnumerateArray().Should().ContainSingle().Which;
        (post.GetProperty("postId").GetGuid(), post.GetProperty("title").GetString(), post.GetProperty("contentSource").GetString())
            .Should().Be((ownSubject.PostId, "Visa Fashion Week opens", own.Host));
        post.TryGetProperty("text", out _).Should().BeFalse("a subject's posts carry titles, never text");

        var calendar = await ReadAsync(reader.GetAsync($"/api/subjects/calendar?from=2026-01-01&to=2026-12-31"));

        calendar.EnumerateArray().Should().ContainSingle(entry => entry.GetProperty("subjectId").GetGuid() == ownSubject.Id).Which.GetProperty("occurrence").GetProperty("isPredicted").GetBoolean().Should().BeTrue();

        var events = await PollAsync(reader, $"/api/subjects/events?limit=1");

        events.GetProperty("data").GetArrayLength().Should().Be(1);
        events.GetProperty("hasMore").GetBoolean().Should().BeTrue("the seeded subjects hold more than one change");

        // The feed is the pool's: read it to its end and keep this subject's changes.
        var changes = new List<string>();
        var page = await PollAsync(reader, $"/api/subjects/events?limit=100");
        while (true)
        {
            changes.AddRange(page.GetProperty("data").EnumerateArray().Where(change => change.GetProperty("subjectId").GetGuid() == ownSubject.Id)
                .Select(change => change.GetProperty("type").GetString()!));

            if (!page.GetProperty("hasMore").GetBoolean())
                break;

            page = await ReadAsync(reader.GetAsync($"/api/subjects/events?limit=100&cursor={Uri.EscapeDataString(page.GetProperty("next").GetString()!)}"));
        }

        changes.Should().Equal("subject.created", "occurrence.added");

        await ExpectAsync(reader.GetAsync($"/api/subjects/calendar?from=2026-01-01"), HttpStatusCode.BadRequest);
        await ExpectAsync(reader.GetAsync($"/api/subjects/events?cursor=AAAA"), HttpStatusCode.BadRequest);
        await ExpectAsync(reader.GetAsync($"/api/subjects?cursor=AAAA"), HttpStatusCode.BadRequest);
        await ExpectAsync(reader.GetAsync($"/api/subjects?type=news"), HttpStatusCode.BadRequest);
        await ExpectAsync(reader.GetAsync($"/api/subjects?year=1899"), HttpStatusCode.BadRequest);
        await ExpectAsync(reader.GetAsync($"/api/subjects?year=soon"), HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SubjectRoutes_ShouldLetATenantReadThePool()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var pool = await PoolLaneAsync(operatorClient);
        var subject = await SeedAsync(operatorClient, pool, "Pool Craft Fair " + Guid.NewGuid().ToString("N")[..6]);
        using var reader = fixture.CreateClient(await KeyAsync(operatorClient, await TenantAsync(operatorClient), "posts:read"));

        await ExpectAsync(reader.GetAsync($"/api/subjects/{subject.Id}"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/subjects/events"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task SubjectRoutes_ShouldSayASubjectIsGone_OnceItsPostIs()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var lane = await PoolLaneAsync(client);
        var name = "Closed Craft Fair " + Unique();
        // Only a link a pipeline checks can be found gone.
        await DataAsync(PostAsync(client, "/api/pipelines", new
        {
            contentSourceId = lane.ContentSourceId, schedules = new object[] { new { type = "check", modeType = "interval", every = "PT6H" } },
        }));
        var subject = await SeedAsync(client, lane, name);
        var route = $"/api/subjects/{subject.Id}";
        (await ReadAsync(client.GetAsync(route))).TryGetProperty("goneAtUtc", out _).Should().BeFalse("its post is live");
        var link = (await DataAsync(client.GetAsync($"/api/posts/{subject.PostId}"))).GetProperty("links")[0];

        var post = await DataAsync(PostAsync(client, "/api/posts/observations", new
        {
            contentSourceId = lane.ContentSourceId,
            observation = new { externalKey = link.GetProperty("externalKey").GetString(), signalType = "strongNegative", reason = "direct_410" },
        }));

        post.GetProperty("status").GetString().Should().Be("gone");
        var read = await ReadAsync(client.GetAsync(route));
        var row = (await ReadAsync(client.GetAsync($"/api/subjects?q={Uri.EscapeDataString(name)}"))).GetProperty("data").EnumerateArray()
            .Single(found => found.GetProperty("id").GetGuid() == subject.Id);
        read.GetProperty("goneAtUtc").GetDateTimeOffset().Should().Be(row.GetProperty("goneAtUtc").GetDateTimeOffset());
    }

    /// <summary>Writes an event with a held 2025 run, a predicted 2026 run, a bound post and creation events.</summary>
    private async Task<(Guid Id, Guid PostId)> SeedAsync(
        HttpClient operatorClient,
        Lane lane,
        string name)
    {
        var postId = await CaptureAsync(operatorClient, lane, "Visa Fashion Week opens");
        Guid subject = Guid.NewGuid(), held = Guid.NewGuid(), predicted = Guid.NewGuid();
        var database = fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"];
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,primary_domain,cadence_type,first_seen_at,last_seen_at,created_at,updated_at)
            VALUES(@subject,'event',@name,lower(@name),'style-fashion','annual',now(),now(),now(),now());
            INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,ends,precision_level,certainty_type,is_predicted,status,place,created_at,updated_at)
            VALUES(@held,@subject,'2025','2025-10-20','2025-10-25','day','stated',false,'held','{"city":"Tashkent"}',now(),now()),
                  (@predicted,@subject,'2026','2026-10-19','2026-10-24','day','estimated',true,'scheduled',NULL,now(),now());
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,confidence,created_at,updated_at)
            VALUES(@post,@subject,sha256('seed'),'extract-event',@held,'announcement',1,now(),now());
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurrence_id,occurred_at,payload)
            VALUES(gen_random_uuid(),@subject,'event','style-fashion','subject.created',NULL,now(),
                       jsonb_build_object('name',@name,'status','active','cadence','annual')),
                  (gen_random_uuid(),@subject,'event','style-fashion','occurrence.added',@held,now(),
                       jsonb_build_object('name',@name,'status','active','cadence','annual'));
            """, connection);
        command.Parameters.AddWithValue("subject", subject);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("held", held);
        command.Parameters.AddWithValue("predicted", predicted);
        command.Parameters.AddWithValue("post", postId);
        await command.ExecuteNonQueryAsync();

        return (subject, postId);
    }

    private static async Task<string> TenantAsync(HttpClient client)
    {
        return (await DataAsync(PostAsync(client, "/api/tenants", new { slug = "subjects-" + Unique(), name = "Subject reader" }))).GetProperty("id").GetString()!;
    }

    private async Task<Lane> LaneAsync(HttpClient client, string tenantId)
    {

        return await ContentSourceAsync(client, tenantId);
    }

    private async Task<Lane> PoolLaneAsync(HttpClient client)
    {
        return await ContentSourceAsync(client, string.Empty);
    }

    private async Task<Lane> ContentSourceAsync(HttpClient client, string tenantId)
    {
        var host = "subjects-" + Unique() + ".example";
        return new Lane(tenantId, await fixture.DeclareContentSourceAsync(host), host);
    }

    private static async Task<string> KeyAsync(
        HttpClient client,
        string tenant,
        params string[] scopes)
    {
        return (await DataAsync(PostAsync(client, $"/api/tenants/{tenant}/api-keys", new { name = "subjects-fixture", scopes })))
            .GetProperty("secret").GetString()!;
    }

    private static async Task<Guid> CaptureAsync(
        HttpClient client,
        Lane lane,
        string title)
    {
        var url = "https://" + lane.Host + "/" + Unique();
        var result = await DataAsync(PostAsync(client, "/api/posts/captures", new
        {
            contentSourceId = lane.ContentSourceId,
            capture = new
            {
                externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = ScfdApiFixture.StartsAt,
                body = Convert.ToBase64String(Encoding.UTF8.GetBytes(title)), contentProjection = title, contentType = "text/plain",
            },
            envelope = new
            {
                schema = "wod.post.v1", type = "event", title, text = "Private body text of the post",
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1", tiersRun = new[] { "deterministic", "rules" } },
            },
        }));

        return result.GetProperty("post").GetProperty("id").GetGuid();
    }

    private static Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        object body)
    {
        return client.PostAsync(
            path,
            new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"));
    }

    private static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> DataAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return await ApiResponses.DataAsync(response);
    }

    /// <summary>Reads a subject route's data, which never holds post text.</summary>
    private static async Task<JsonElement> ReadAsync(Task<HttpResponseMessage> request)
    {
        using var response = await request;

        (await response.Content.ReadAsStringAsync()).Should().NotContain("Private body text", "subject reads never return post text");

        return await ApiResponses.DataAsync(response);
    }

    /// <summary>Reads a feed page until it has an event; the feed shows only rows below the snapshot horizon.</summary>
    private static async Task<JsonElement> PollAsync(HttpClient client, string path)
    {
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            var page = await ReadAsync(client.GetAsync(path));

            if (page.GetProperty("data").GetArrayLength() > 0 || elapsed.Elapsed > TimeSpan.FromSeconds(5))
                return page;

            await Task.Delay(50);
        }
    }

    private static string Unique()
    {
        return Guid.NewGuid().ToString("N")[..12];
    }

    private sealed record Lane(
        string TenantId,
        string ContentSourceId,
        string Host);
}
