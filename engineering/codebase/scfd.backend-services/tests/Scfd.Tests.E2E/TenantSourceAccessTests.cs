using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.E2E;

/// <summary>A tenant key against the pool's non-shareable sources on every route family, and against scope ports.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class TenantSourceAccessTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task TenantKey_ShouldFindANonShareablePoolSourceMissing_OnEveryRoute()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var pool = await PoolAsync(registry);
        var hidden = await SourceAsync(registry, pool.Id, poolShareable: false);
        var shared = await SourceAsync(registry, pool.Id);
        var hiddenPipeline = await PipelineAsync(registry, hidden);
        var sharedPipeline = await PipelineAsync(registry, shared);
        var hiddenOnly = await CaptureAsync(posts, hidden);
        var origin = $"urn:tenant-access:{Guid.NewGuid():N}";
        var merged = await CaptureAsync(posts, shared, origin);

        (await CaptureAsync(posts, hidden, origin)).Should().Be(merged);

        var tenant = await TenantAsync(registry);
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var reader = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "pipelines:read", "posts:read"));

        await ExpectAsync(reader.GetAsync($"/api/sources/{hidden.Id}"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/sources/{hidden.Id}/capabilities"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/sources/{hidden.Id}/summary"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/sources/{hidden.Id}/posts"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.PostAsJsonAsync($"/api/sources/{hidden.Id}/posts/query", new { }), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/sources/{hidden.Id}/runs"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/pipelines/{hiddenPipeline.Id}"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/pipelines/{hiddenPipeline.Id}/stages"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/runs?pipelineId={hiddenPipeline.Id}"), HttpStatusCode.NotFound);
        await ExpectAsync(reader.GetAsync($"/api/posts/{hiddenOnly}?containerId={pool.Id}"), HttpStatusCode.NotFound);

        await ExpectAsync(reader.GetAsync($"/api/sources/{shared.Id}"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/sources/{shared.Id}/capabilities"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/sources/{shared.Id}/posts"), HttpStatusCode.OK);
        await ExpectAsync(reader.PostAsJsonAsync($"/api/sources/{shared.Id}/posts/query", new { }), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/sources/{shared.Id}/runs"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/pipelines/{sharedPipeline.Id}"), HttpStatusCode.OK);
        await ExpectAsync(reader.GetAsync($"/api/runs?pipelineId={sharedPipeline.Id}"), HttpStatusCode.OK);

        Ids(await DataAsync(await reader.GetAsync($"/api/sources?containerId={pool.Id}")), "id")
            .Should().Contain(shared.Id.ToString()).And.NotContain(hidden.Id.ToString());
        Ids(await DataAsync(await reader.GetAsync($"/api/sources/overview?containerId={pool.Id}")), "sourceId")
            .Should().Contain(shared.Id.ToString()).And.NotContain(hidden.Id.ToString());
        Ids(await DataAsync(await reader.GetAsync($"/api/pipelines?containerId={pool.Id}")), "id")
            .Should().Contain(sharedPipeline.Id.ToString()).And.NotContain(hiddenPipeline.Id.ToString());
        Ids(await DataAsync(await reader.GetAsync($"/api/posts?containerId={pool.Id}&limit=500")), "id")
            .Should().NotContain(hiddenOnly.ToString());

        var tenantView = await DataAsync(await reader.GetAsync($"/api/posts/{merged}?containerId={pool.Id}"));
        var operatorView = await DataAsync(await admin.GetAsync($"/api/posts/{merged}?containerId={pool.Id}"));

        Ids(tenantView.GetProperty("links"), "sourceId").Should().Equal(shared.Id.ToString());
        Ids(operatorView.GetProperty("links"), "sourceId").Should().BeEquivalentTo(shared.Id.ToString(), hidden.Id.ToString());

        await ExpectAsync(admin.GetAsync($"/api/sources/{hidden.Id}"), HttpStatusCode.OK);
        await ExpectAsync(admin.GetAsync($"/api/sources/{hidden.Id}/posts"), HttpStatusCode.OK);
        await ExpectAsync(admin.GetAsync($"/api/pipelines/{hiddenPipeline.Id}"), HttpStatusCode.OK);
        await ExpectAsync(admin.GetAsync($"/api/posts/{hiddenOnly}?containerId={pool.Id}"), HttpStatusCode.OK);
    }

    [Fact]
    public async Task TenantKey_ShouldSeeNoDuplicateReference_ToANonShareablePoolSource_InASourcesPosts()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var pool = await PoolAsync(registry);
        var hidden = await SourceAsync(registry, pool.Id, poolShareable: false);
        var shared = await SourceAsync(registry, pool.Id);
        var text = $"On March 5 at 16:30 the atelier {Guid.NewGuid():N} hosts a couture masterclass on the colours of the spring fashion week.";
        await CaptureAsync(posts, hidden, $"urn:tenant-access:{Guid.NewGuid():N}", text);
        var copy = await CaptureAsync(posts, shared, $"urn:tenant-access:{Guid.NewGuid():N}", text);
        var tenant = await TenantAsync(registry);
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var reader = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "posts:read"));

        Row(await DataAsync(await admin.GetAsync($"/api/sources/{shared.Id}/posts")), copy)
            .GetProperty("duplicate").GetProperty("referenceSourceId").GetString()
            .Should().Be(hidden.Id.ToString(), "the shared copy matches the hidden source's reading, and the operator sees it");

        HasDuplicate(Row(await DataAsync(await reader.GetAsync($"/api/sources/{shared.Id}/posts")), copy))
            .Should().BeFalse("a tenant's list of a shared source's posts drops a duplicate reference to a hidden link");
        HasDuplicate(Row((await DataAsync(await reader.PostAsJsonAsync($"/api/sources/{shared.Id}/posts/query", new { }))).GetProperty("items"), copy))
            .Should().BeFalse("a tenant's query of a shared source's posts drops it too");
    }

    [Fact]
    public async Task TenantKey_ShouldFindAPoolPostWithoutLinksMissing_ButReadOneInItsOwnContainer()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var pool = await PoolAsync(registry);
        var hidden = await SourceAsync(registry, pool.Id, poolShareable: false);
        var shared = await SourceAsync(registry, pool.Id);
        var origin = $"urn:tenant-access:{Guid.NewGuid():N}";
        var loser = await CaptureAsync(posts, hidden, origin, shape: envelope => envelope with { Author = new PostAuthor { Name = "Closed atelier" } });

        (await CaptureAsync(posts, shared, origin)).Should().Be(loser);

        var survivor = await CaptureAsync(posts, shared, $"urn:tenant-access:{Guid.NewGuid():N}", $"Survivor listing {Guid.NewGuid():N}");
        var hiddenLink = (await posts.GetPostAsync(pool.Id, loser)).ValueOrThrow().Links.Single(link => link.SourceId == hidden.Id).Id.ToString();
        (await posts.MergeAsync(pool.Id, survivor, loser)).ValueOrThrow();

        var tenant = await TenantAsync(registry);
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var reader = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "posts:read"));

        FieldLinks(await DataAsync(await admin.GetAsync($"/api/posts/{loser}?containerId={pool.Id}")))
            .Should().Contain(hiddenLink, "the merged loser's stored field sources still name the links that moved to the survivor");

        await ExpectAsync(reader.GetAsync($"/api/posts/{loser}?containerId={pool.Id}"), HttpStatusCode.NotFound);
        Ids(await DataAsync(await reader.GetAsync($"/api/posts?containerId={pool.Id}&limit=500")), "id")
            .Should().NotContain(loser.ToString(), "a pool post without links is withheld from a tenant's list too");

        var own = (await registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = tenant.Id })).ValueOrThrow();
        var ownSource = await SourceAsync(registry, own.Id, poolShareable: false);
        var ownText = $"Own atelier listing {Guid.NewGuid():N}";
        var ownLoser = await CaptureAsync(posts, ownSource, text: ownText);
        var ownSurvivor = await CaptureAsync(posts, ownSource, text: $"Own survivor listing {Guid.NewGuid():N}");
        (await posts.MergeAsync(own.Id, ownSurvivor, ownLoser)).ValueOrThrow();

        var ownView = await DataAsync(await reader.GetAsync($"/api/posts/{ownLoser}?containerId={own.Id}"));

        ownView.GetProperty("id").GetGuid().Should().Be(ownLoser, "a post without links in a tenant's own container is still returned");
        ownView.GetProperty("links").GetArrayLength().Should().Be(0);
        ownView.GetProperty("base").GetProperty("text").GetString().Should().Be(ownText, "a tenant's own post is never narrowed");
    }

    [Fact]
    public async Task TenantKey_ShouldBeRefusedAScopeOnAnotherPort_WhileTheOperatorIsNot()
    {
        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = await TenantAsync(registry);
        var container = (await registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Private, TenantId = tenant.Id }))
            .ValueOrThrow();
        var source = await SourceAsync(registry, container.Id);
        var host = source.Handle;
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var manager = fixture.CreateClient(await KeyAsync(admin, tenant.Id, "pipelines:read", "pipelines:manage"));

        object Declaration(string url) => new { containerId = container.Id, sourceId = source.Id, scope = new { url } };
        object Update(string url) => new { scope = new { url }, schedules = Array.Empty<object>() };

        await ExpectAsync(manager.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}:8443/events")), HttpStatusCode.Forbidden);
        await ExpectAsync(manager.PostAsJsonAsync("/api/pipelines", Declaration($"http://{host}:443/events")), HttpStatusCode.Forbidden);

        var tenantPipeline = await CreatedAsync(manager.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}/events")));

        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{tenantPipeline}", Update($"https://{host}:8443/events")),
            HttpStatusCode.Forbidden);

        var operatorPipeline = await CreatedAsync(admin.PostAsJsonAsync("/api/pipelines", Declaration($"https://{host}:8443/archive")));

        await ExpectAsync(manager.PutAsJsonAsync($"/api/pipelines/{operatorPipeline}", Update($"https://{host}:8443/archive")),
            HttpStatusCode.OK);
    }

    private static async Task<ContainerModel> PoolAsync(IRegistrationBroker registry) =>
        (await registry.ListContainersAsync(null)).ValueOrThrow().SingleOrDefault(container => container.Kind == ContainerKind.Pool)
        ?? (await registry.RegisterContainerAsync(new ContainerRegistration { Kind = ContainerKind.Pool })).ValueOrThrow();

    private static async Task<TenantModel> TenantAsync(IRegistrationBroker registry) =>
        (await registry.RegisterTenantAsync(new TenantRegistration
        {
            Slug = "tenant-access-" + Guid.NewGuid().ToString("N")[..12], Name = "Tenant access fixture",
        })).ValueOrThrow();

    private static async Task<SourceModel> SourceAsync(IRegistrationBroker registry, Guid containerId, bool poolShareable = true) =>
        (await registry.RegisterSourceAsync(new SourceRegistration
        {
            ContainerId = containerId, Family = SourceFamily.Site, Handle = $"tenant-access-{Guid.NewGuid():N}.example",
            Coverage = SourceCoverage.Whole, Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch,
            PoolShareable = poolShareable,
        })).ValueOrThrow();

    private static async Task<PipelineModel> PipelineAsync(IRegistrationBroker registry, SourceModel source) =>
        (await registry.DeclarePipelineAsync(new PipelineDeclaration { ContainerId = source.ContainerId, SourceId = source.Id })).ValueOrThrow();

    private static async Task<Guid> CaptureAsync(IPostBroker posts, SourceModel source, string? originKey = null, string text = "Tenant access listing",
        Func<PostEnvelope, PostEnvelope>? shape = null)
    {
        var url = $"https://{source.Handle}/listing-{Guid.NewGuid():N}";
        var capture = new Capture
        {
            ExternalKey = url, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = DateTimeOffset.UtcNow, HttpStatus = 200,
            Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, ContentType = "text/plain", OriginKey = originKey,
        };
        var envelope = new PostEnvelope
        {
            Title = text, Text = text, Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await posts.SaveCaptureAsync(source.ContainerId, source.Id, null, capture, shape is null ? envelope : shape(envelope))).ValueOrThrow().Post.Id;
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
