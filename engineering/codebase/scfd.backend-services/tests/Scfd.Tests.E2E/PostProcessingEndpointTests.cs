using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.E2E;

/// <summary>Checks who can read processor evidence and which saved capture each result describes.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class PostProcessingEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task Processing_ShouldRequirePostReadScope()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var own = await LaneAsync(scope.ServiceProvider);
        var other = await LaneAsync(scope.ServiceProvider);
        var at = DateTimeOffset.UtcNow;
        var ownCapture = await CaptureAsync(scope.ServiceProvider, own, at, "Own listing");
        var otherCapture = await CaptureAsync(scope.ServiceProvider, other, at, "Foreign listing");
        await SeedResultAsync(own, ownCapture, at, at.AddSeconds(1), "own evidence");
        await SeedResultAsync(other, otherCapture, at, at.AddSeconds(1), "foreign evidence");
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var anonymous = fixture.CreateClient();
        using var reader = fixture.CreateClient(await KeyAsync(admin, own.TenantId, "posts:read"));
        using var narrow = fixture.CreateClient(await KeyAsync(admin, own.TenantId, "events:read"));

        var ownPath = Path(ownCapture.Post.Id);
        var foreignPath = Path(otherCapture.Post.Id);
        await ExpectAsync(anonymous, ownPath, HttpStatusCode.Unauthorized);
        await ExpectAsync(narrow, ownPath, HttpStatusCode.Forbidden);
        await ExpectAsync(reader, foreignPath, HttpStatusCode.OK);

        var result = (await ResultsAsync(reader, ownPath)).Single();

        result.GetProperty("contentSourceId").GetGuid().Should().Be(own.ContentSourceId);
        result.GetProperty("output").GetProperty("evidence").GetString().Should().Be("own evidence");
        (await ResultsAsync(admin, foreignPath)).Single().GetProperty("contentSourceId").GetGuid().Should().Be(other.ContentSourceId);
    }

    [Fact]
    public async Task Processing_ShouldFilterTheContentSourceBeforeLimitingMergedPostResults()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var first = await LaneAsync(scope.ServiceProvider);
        var second = await ContentSourceLaneAsync(registry, first.TenantId);
        var origin = $"urn:listing:{Guid.NewGuid():N}";
        var at = DateTimeOffset.UtcNow;
        var firstCapture = await CaptureAsync(scope.ServiceProvider, first, at, "First source", origin);
        var secondCapture = await CaptureAsync(scope.ServiceProvider, second, at, "Second source", origin);

        secondCapture.Post.Id.Should().Be(firstCapture.Post.Id);

        var firstRun = await SeedResultAsync(first, firstCapture, at, at.AddSeconds(1), "first evidence");
        var secondRun = await SeedResultAsync(second, secondCapture, at, at.AddSeconds(2), "second evidence");
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var path = Path(firstCapture.Post.Id) + "&limit=1";

        (await ResultsAsync(admin, path)).Single().GetProperty("runId").GetGuid().Should().Be(secondRun);
        (await ResultsAsync(admin, path + $"&contentSourceId={first.ContentSourceId}")).Single()
            .GetProperty("runId").GetGuid().Should().Be(firstRun);
        (await ResultsAsync(admin, path + $"&contentSourceId={Guid.NewGuid()}")).Should().BeEmpty();
    }

    [Fact]
    public async Task Processing_ShouldReturnNewestResultsAndIdentifyTheCurrentCapture()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var lane = await LaneAsync(scope.ServiceProvider);
        var at = DateTimeOffset.UtcNow;
        var older = await CaptureAsync(scope.ServiceProvider, lane, at, "Original listing description");
        var olderRun = await SeedResultAsync(lane, older, at, at.AddSeconds(1), "original evidence");
        var current = await CaptureAsync(scope.ServiceProvider, lane, at.AddMinutes(1), "Edited listing description");

        current.Post.Id.Should().Be(older.Post.Id);

        var currentRun = await SeedResultAsync(lane, current, at.AddMinutes(1), at.AddMinutes(2), "current evidence");
        var pendingRun = await SeedResultAsync(lane, current, at.AddMinutes(3), null, null, "rental-terms@next");
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var path = Path(current.Post.Id);

        var results = await ResultsAsync(admin, path);

        results.Select(result => result.GetProperty("runId").GetGuid()).Should().Equal(pendingRun, currentRun, olderRun);
        results.Select(result => result.GetProperty("captureId").GetGuid()).Should()
            .Equal(current.CaptureId!.Value, current.CaptureId.Value, older.CaptureId!.Value);
        results.Select(result => result.GetProperty("isCurrent").GetBoolean()).Should().Equal(true, true, false);
        results.Select(result => result.GetProperty("runStatus").GetString()).Should().Equal("queued", "completed", "completed");
        results[1].GetProperty("output").GetProperty("evidence").GetString().Should().Be("current evidence");
        results[2].GetProperty("output").GetProperty("evidence").GetString().Should().Be("original evidence");

        (await ResultsAsync(admin, path + "&limit=1")).Single().GetProperty("runId").GetGuid().Should().Be(pendingRun);
        (await ResultsAsync(admin, path + "&limit=100")).Should().HaveCount(3);

        await ExpectAsync(admin, path + "&limit=0", HttpStatusCode.BadRequest);
        await ExpectAsync(admin, path + "&limit=101", HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Processing_ShouldHideRetainedResultsAfterAPostIsPurged()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var lane = await LaneAsync(scope.ServiceProvider);
        var at = DateTimeOffset.UtcNow;
        var capture = await CaptureAsync(scope.ServiceProvider, lane, at, "Listing to purge");
        await SeedResultAsync(lane, capture, at, at.AddSeconds(1), "retained evidence");
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var path = Path(capture.Post.Id);
        (await ResultsAsync(admin, path)).Should().ContainSingle();

        // Set the tombstone while leaving a stale result in place to exercise the read boundary.
        await using var connection = await OpenDatabaseAsync();
        await using var purge = new NpgsqlCommand("UPDATE scfd.posts SET purged_at=@at WHERE id=@post", connection);
        purge.Parameters.AddWithValue("at", at.AddMinutes(1));
        purge.Parameters.AddWithValue("post", capture.Post.Id);
        (await purge.ExecuteNonQueryAsync()).Should().Be(1);

        await ExpectAsync(admin, path, HttpStatusCode.NotFound);
    }

    private static async Task<Lane> LaneAsync(IServiceProvider services)
    {
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var slug = "processing-" + Guid.NewGuid().ToString("N")[..12];
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = "Processing fixture" })).ValueOrThrow();
        return await ContentSourceLaneAsync(registry, tenant.Id);
    }

    private static async Task<Lane> ContentSourceLaneAsync(IRegistrationBroker registry, Guid tenantId)
    {
        var host = $"processing-{Guid.NewGuid():N}.example";
        var source = (await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(host) },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration { ContentSourceId = source.Id })).ValueOrThrow();

        return new(tenantId, source.Id, pipeline.Id, host);
    }

    private static async Task<CaptureSaveResult> CaptureAsync(
        IServiceProvider services,
        Lane lane,
        DateTimeOffset at,
        string text,
        string? originKey = null)
    {
        var url = $"https://{lane.Host}/listing";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = at, HttpStatus = 200,
            Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, ContentType = "text/plain", OriginKey = originKey,
        };
        var envelope = new PostEnvelope
        {
            Title = text, Text = text, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
        var posts = services.GetRequiredService<IPostBroker>();

        return (await posts.SaveCaptureAsync(lane.ContentSourceId, null, capture, envelope)).ValueOrThrow();
    }

    private async Task<Guid> SeedResultAsync(
        Lane lane,
        CaptureSaveResult capture,
        DateTimeOffset queuedAt,
        DateTimeOffset? processedAt,
        string? evidence,
        string processor = "rental-terms@fixture")
    {
        await using var connection = await OpenDatabaseAsync();
        await using var seed = new NpgsqlCommand("""
            WITH run AS (
                INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status)
                VALUES(@run,@pipeline,'post_content_processing','manual',@queued,@queued,@status)
                RETURNING id
            )
            INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result)
            SELECT @capture,@processor,@link,id,@queued,@processed,@output FROM run
            """, connection);
        var runId = Guid.NewGuid();
        seed.Parameters.AddWithValue("run", runId);
        seed.Parameters.AddWithValue("pipeline", lane.PipelineId);
        seed.Parameters.AddWithValue("capture", capture.CaptureId!.Value);
        seed.Parameters.AddWithValue("link", capture.LinkId);
        seed.Parameters.AddWithValue("processor", processor);
        seed.Parameters.AddWithValue("queued", queuedAt);
        seed.Parameters.AddWithValue("status", processedAt is null ? "queued" : "completed");
        seed.Parameters.AddWithValue("processed", NpgsqlDbType.TimestampTz, (object?)processedAt ?? DBNull.Value);
        seed.Parameters.AddWithValue("output", NpgsqlDbType.Jsonb,
            evidence is null ? DBNull.Value : JsonSerializer.Serialize(new { schema = "fixture.v1", evidence }));
        (await seed.ExecuteNonQueryAsync()).Should().Be(1);

        return runId;
    }

    private async Task<NpgsqlConnection> OpenDatabaseAsync()
    {
        var configuration = fixture.Host.Services.GetRequiredService<IConfiguration>();
        var connection = new NpgsqlConnection(configuration["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();

        return connection;
    }

    private static string Path(Guid postId)
    {
        return $"/api/posts/{postId}/processing?";
    }

    private static async Task<string> KeyAsync(
        HttpClient admin,
        Guid tenantId,
        string scope)
    {
        using var response = await admin.PostAsJsonAsync($"/api/tenants/{tenantId}/api-keys",
            new { name = "processing-fixture", scopes = new[] { scope } });

        return (await DataAsync(response, HttpStatusCode.Created)).GetProperty("secret").GetString()!;
    }

    private static async Task<JsonElement[]> ResultsAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);

        return (await DataAsync(response)).EnumerateArray().ToArray();
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        response.StatusCode.Should().Be(expected);

        var content = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(content);
        return document.RootElement.GetProperty("data").Clone();
    }

    private static async Task ExpectAsync(
        HttpClient client,
        string path,
        HttpStatusCode status)
    {
        using var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private sealed record Lane(
        Guid TenantId,
        Guid ContentSourceId,
        Guid PipelineId,
        string Host);
}
