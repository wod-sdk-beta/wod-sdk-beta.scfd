using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.E2E;

/// <summary>A tenant key against the one pool's sources on every route family, and against scope ports.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class TenantPostSourceAccessTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task TenantKey_ShouldReadEveryPostSourceOfThePool_WhenItHoldsTheScope_AndBeRefusedWithoutIt()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var first = await PostSourceAsync(registry);
        var second = await PostSourceAsync(registry);
        var firstPipeline = await PipelineAsync(registry, first);
        var secondPipeline = await PipelineAsync(registry, second);
        var firstPost = await CaptureAsync(posts, first);
        var tenant = await TenantAsync(registry);
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var reader = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "pipelines:read", "posts:read"));
        using var blind = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "pipelines:read"));

        foreach (var source in new[] { first, second })
        {
            await ExpectAsync(reader.GetAsync($"/api/post-sources/{source.Id}"), HttpStatusCode.OK);
            await ExpectAsync(reader.GetAsync($"/api/post-sources/{source.Id}/capabilities"), HttpStatusCode.OK);
            await ExpectAsync(reader.GetAsync($"/api/post-sources/{source.Id}/posts"), HttpStatusCode.OK);
            await ExpectAsync(reader.PostAsJsonAsync($"/api/post-sources/{source.Id}/posts/query", new { }), HttpStatusCode.OK);
            await ExpectAsync(reader.GetAsync($"/api/post-sources/{source.Id}/runs"), HttpStatusCode.OK);
        }

        await ExpectAsync(reader.GetAsync($"/api/pipelines/{firstPipeline.Id}"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/runs?pipelineId={secondPipeline.Id}"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/posts/{firstPost}"), HttpStatusCode.OK);

        Ids(await DataAsync(await reader.GetAsync("/api/post-sources")), "id").Should().Contain([first.Id.ToString(), second.Id.ToString()]);
        Ids(await DataAsync(await reader.GetAsync("/api/pipelines")), "id").Should().Contain([firstPipeline.Id.ToString(), secondPipeline.Id.ToString()]);

        await ExpectAsync(blind.GetAsync($"/api/posts/{firstPost}"), HttpStatusCode.Forbidden);
        await ExpectAsync(blind.GetAsync($"/api/post-sources/{first.Id}/posts"), HttpStatusCode.Forbidden);
        await ExpectAsync(blind.GetAsync($"/api/pipelines/{firstPipeline.Id}"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task TenantKey_ShouldBeRefusedAScopeOnAnotherPort_WhileTheOperatorIsNot()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = await TenantAsync(registry);
        var source = await PostSourceAsync(registry);
        var host = source.Url.IdnHost;
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var manager = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "pipelines:read", "pipelines:manage"));

        object Declaration(string url) => new { postSourceId = source.Id, scope = new { url } };
        object Update(string url) => new { scope = new { url }, schedules = Array.Empty<object>() };

        // Declaring a pipeline is the operator's; a tenant key with pipelines:manage keeps updating one, but not onto another port.
        await ExpectAsync(manager.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}/events")), HttpStatusCode.Forbidden);

        var tenantPipeline = await CreatedAsync(admin.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}/events")));

        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{tenantPipeline}", Update($"https://{host}/events")), HttpStatusCode.OK);
        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{tenantPipeline}", Update($"https://{host}:8443/events")),
            HttpStatusCode.Forbidden);
        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{tenantPipeline}", Update($"http://{host}:443/events")),
            HttpStatusCode.Forbidden);

        var operatorPipeline = await CreatedAsync(admin.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}:8443/archive")));

        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{operatorPipeline}", Update($"https://{host}:8443/archive")),
            HttpStatusCode.OK);
    }

    private static async Task<TenantModel> TenantAsync(IRegistrationBroker registry) =>
        (await registry.RegisterTenantAsync(new TenantRegistration
        {
            Slug = "tenant-access-" + Guid.NewGuid().ToString("N")[..12], Name = "Tenant access fixture",
        })).ValueOrThrow();

    private static async Task<PostSourceModel> PostSourceAsync(IRegistrationBroker registry)
    {
        var handle = $"tenant-access-{Guid.NewGuid():N}.example";

        return (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap),
            PostPublisherId = await registry.Declarer().PublisherIdAsync(handle),
        })).ValueOrThrow();
    }

    private static async Task<PipelineModel> PipelineAsync(IRegistrationBroker registry, PostSourceModel source) =>
        (await registry.DeclarePipelineAsync(new PipelineDeclaration { PostSourceId = source.Id })).ValueOrThrow();

    private static async Task<Guid> CaptureAsync(IPostBroker posts, PostSourceModel source, string? originKey = null, string text = "Tenant access listing",
        Func<PostEnvelope, PostEnvelope>? shape = null)
    {
        var url = $"https://{source.Url.IdnHost}/listing-{Guid.NewGuid():N}";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = DateTimeOffset.UtcNow, HttpStatus = 200,
            Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, ContentType = "text/plain", OriginKey = originKey,
        };
        var envelope = new PostEnvelope
        {
            Title = text, Text = text, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await posts.SaveCaptureAsync(source.Id, null, capture, shape is null ? envelope : shape(envelope))).ValueOrThrow().Post.Id;
    }

    private static async Task<string> KeyAsync(HttpClient admin, Guid tenantId, params string[] scopes)
    {
        var response = await admin.PostAsJsonAsync($"/api/tenants/{tenantId}/api-keys", new { name = "tenant-access", scopes });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await DataAsync(response)).GetProperty("secret").GetString()!;
    }

    private static async Task<Guid> CreatedAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await DataAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task ExpectAsync(Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        using var response = await request;

        response.StatusCode.Should().Be(status, await response.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(body);
            using var document = JsonDocument.Parse(body);
            return document.RootElement.GetProperty("data").Clone();
        }
    }

    private static string[] Ids(JsonElement array, string property) =>
        [.. array.EnumerateArray().Select(row => row.GetProperty(property).GetString()!)];

    private static JsonElement Row(JsonElement array, Guid postId) =>
        array.EnumerateArray().Single(row => row.GetProperty("postId").GetGuid() == postId);

    private static bool HasDuplicate(JsonElement row) =>
        row.TryGetProperty("duplicate", out var duplicate) && duplicate.ValueKind != JsonValueKind.Null;

    private static string[] FieldLinks(JsonElement post) =>
        post.TryGetProperty("fieldSources", out var fields) && fields.ValueKind == JsonValueKind.Object
            ? [.. fields.EnumerateObject().Select(field => field.Value.GetString()!)]
            : [];
}
