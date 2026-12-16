using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.E2E;

/// <summary>The registration API on the wire: <c>{ data }</c> envelope, enums, problems, key scopes, tenancy.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RegistrationEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task Api_ShouldAnswer401Problem_WhenNoKeyOrAMalformedKeyIsSent()
    {
        using var anonymous = fixture.CreateClient();
        using var malformed = fixture.CreateClient("hv_short");

        using var none = await anonymous.GetAsync("/api/tenants");
        using var bad = await malformed.GetAsync("/api/tenants");

        none.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        none.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        bad.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PostTenant_ShouldAnswer201WithTheTenantInTheEnvelope_WhenTheOperatorRegistersIt()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var slug = $"events-{Unique()}";

        using var response = await PostAsync(client, "/api/tenants", $$"""{"slug":" {{slug.ToUpperInvariant()}} ","name":"Events"}""");

        response.StatusCode.Should().Be(HttpStatusCode.Created);

        var tenant = await DataAsync(response);

        tenant.GetProperty("slug").GetString().Should().Be(slug);
        tenant.GetProperty("status").GetString().Should().Be("active");
    }

    [Fact]
    public async Task PostTenant_ShouldAnswer400Problem_WhenTheSlugIsMalformedOrTheNameMissing()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        using var malformed = await PostAsync(client, "/api/tenants", """{"slug":"Bad Slug","name":"Events"}""");
        using var missing = await PostAsync(client, "/api/tenants", """{"slug":"events-missing-name"}""");

        malformed.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        malformed.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ContentPublisher_ShouldRefuseADeclaration_WhenPostedOverHttp()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        using var posted = await PostAsync(client, "/api/content-publishers", """{"key":"posted","name":"Posted","description":null}""");

        posted.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetContentPublishers_ShouldReturnTheDeclaredPublisherWithItsUploadedLogo()
    {
        var declarer = new HostSourceDeclarer(fixture.Host.Services);
        var key = new OrganizationKey($"publisher_{Unique()}");
        var declared = (await declarer.DeclareContentPublisherAsync(new ContentPublisherSpec
        {
            Key = key, Name = key.Value, Description = "A publisher with a logo.", Logo = ContentPublisherTestLogo.Svg,
        })).ValueOrThrow();

        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var response = await client.GetAsync("/api/content-publishers");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var publisher = (await DataAsync(response)).EnumerateArray()
            .Single(row => row.GetProperty("id").GetGuid() == declared.Id)
            .Deserialize<ContentPublisherDto>(JsonSerializerOptions.Web)!;
        publisher.Should().Be(declared);

        await using var scope = fixture.Host.Services.CreateAsyncScope();
        var files = scope.ServiceProvider.GetRequiredService<IFileStoreBroker>();
        var logo = (await files.GetAsync(new FileId(publisher.LogoFileId))).ValueOrThrow();
        logo.Sha256.Should().Be(Convert.ToHexStringLower(
            System.Security.Cryptography.SHA256.HashData(ContentPublisherTestLogo.Svg.Content.Span)));
    }

    [Fact]
    public async Task ContentSource_ShouldRefuseARegistration_WhenPostedOverHttp()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        using var posted = await PostAsync(client, "/api/content-sources", """{"family":"site","handle":"posted.example","posture":"ownFetch"}""");

        posted.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Put_ShouldReturn404_WhenAnOperatorTriesToEditADeclaredSource()
    {
        var id = await fixture.DeclareContentSourceAsync("declaration.example");
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var route = $"/api/content-sources/{id}";
        using var before = await client.GetAsync(route);
        var originalName = (await DataAsync(before)).GetProperty("name").GetString();
        originalName.Should().NotBeNullOrWhiteSpace().And.NotBe("Edited");
        using var edit = new StringContent("""{"name":"Edited"}""", Encoding.UTF8, "application/json");

        using var response = await client.PutAsync(route, edit);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var after = await client.GetAsync(route);
        (await DataAsync(after)).GetProperty("name").GetString().Should().Be(originalName);
    }

    [Fact]
    public async Task ContentSource_ShouldReadCamelCaseEnums_WhenTheCodeDeclaresIt()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var declarer = new HostSourceDeclarer(fixture.Host.Services);
        var declared = (await declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("https://voyage.uz/events") with { ContentPublisherKey = await declarer.PublisherKeyAsync("voyage") },
            CapabilityPolicy = new CapabilityPolicy
            {
                Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { Lane = "detail", MaxUsdPerMonth = 3 } },
            },
        })).ValueOrThrow();

        using var response = await client.GetAsync($"/api/content-sources/{declared.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var source = await DataAsync(response);

        source.GetProperty("key").GetString().Should().Be("https_voyage_uz_events_source");
        source.GetProperty("platformInstanceType").GetString().Should().Be("other");
        source.GetProperty("url").GetString().Should().Be("https://voyage.uz/events");
        source.GetProperty("readMethod").GetString().Should().Be("page");
        source.GetProperty("robotsPolicyType").GetString().Should().Be("obey");
        source.GetProperty("capabilityPolicy").GetProperty("steps").GetProperty("detail").GetProperty("lane").GetString().Should().Be("detail");
    }

    [Fact]
    public async Task TenantKey_ShouldBeForbiddenOperatorRoutes_WhenItHoldsTenantScopesOnly()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await TenantAsync(operatorClient);
        using var tenantClient = fixture.CreateClient(await KeyAsync(operatorClient, tenant, "pipelines:manage", "pipelines:read"));

        using var tenants = await tenantClient.GetAsync("/api/tenants");
        using var pace = await tenantClient.PutAsync($"/api/content-sources/{Guid.NewGuid()}/reading", new StringContent("""{"minDelayMs":5000}""", Encoding.UTF8, "application/json"));

        tenants.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        pace.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TenantKey_ShouldReadPipelinesButNotDeclareThem_EvenWithPipelinesManage()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await TenantAsync(operatorClient);
        var source = await ContentSourceAsync();
        using var manager = fixture.CreateClient(await KeyAsync(operatorClient, own, "pipelines:manage", "pipelines:read"));
        using var readOnly = fixture.CreateClient(await KeyAsync(operatorClient, own, "pipelines:read"));

        using var declared = await PostAsync(operatorClient, "/api/pipelines", Pipeline(source));
        using var managerRefused = await PostAsync(manager, "/api/pipelines", Pipeline(source));
        using var readOnlyRefused = await PostAsync(readOnly, "/api/pipelines", Pipeline(source));

        declared.StatusCode.Should().Be(HttpStatusCode.Created);
        managerRefused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        readOnlyRefused.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var pipeline = await DataAsync(declared);
        var id = pipeline.GetProperty("id").GetString();

        pipeline.GetProperty("status").GetString().Should().Be("active");
        pipeline.GetProperty("schedules")[0].GetProperty("every").GetString().Should().Be("PT1H");

        using var read = await manager.GetAsync($"/api/pipelines/{id}");
        using var list = await manager.GetAsync("/api/pipelines");

        read.StatusCode.Should().Be(HttpStatusCode.OK);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PipelineDeclaration_ShouldBeForbidden_ForATenantKeyHoldingEveryScope()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await TenantAsync(operatorClient);
        var source = await ContentSourceAsync();
        using var everything = fixture.CreateClient(await KeyAsync(operatorClient, tenant, "pipelines:manage", "pipelines:read",
            "pipelines:run", "posts:read", "subscriptions:manage"));

        using var declared = await PostAsync(everything, "/api/pipelines", Pipeline(source));

        declared.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RevokedKey_ShouldAnswer401_WhenItIsPresentedAgain()
    {
        using var operatorClient = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var tenant = await TenantAsync(operatorClient);
        using var issued = await PostAsync(operatorClient, $"/api/tenants/{tenant}/api-keys", """{"name":"short-lived","scopes":["pipelines:read"]}""");
        var key = await DataAsync(issued);
        var secret = key.GetProperty("secret").GetString()!;
        var keyId = key.GetProperty("key").GetProperty("id").GetString();
        using var client = fixture.CreateClient(secret);

        using var before = await client.GetAsync($"/api/pipelines");
        using var revoke = await operatorClient.DeleteAsync($"/api/tenants/{tenant}/api-keys/{keyId}");
        using var after = await client.GetAsync($"/api/pipelines");

        before.StatusCode.Should().Be(HttpStatusCode.OK);
        revoke.StatusCode.Should().Be(HttpStatusCode.OK);
        (await DataAsync(revoke)).GetProperty("status").GetString().Should().Be("revoked");
        after.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private static string Unique() => Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public async Task Capabilities_ShouldUseTheInstalledAdapter()
    {
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var own = await TenantAsync(admin);
        var other = await TenantAsync(admin);
        var source = await ContentSourceAsync();
                using var reader = fixture.CreateClient(await KeyAsync(admin, own, "pipelines:read"));
        using var anonymous = fixture.CreateClient();

        (await anonymous.GetAsync($"/api/content-sources/{source}/capabilities")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var response = await reader.GetAsync($"/api/content-sources/{source}/capabilities");
        JsonElement metadata = await DataAsync(response);

        metadata.GetProperty("contentSourceId").GetString().Should().Be(source);
        metadata.GetProperty("adapterKey").GetString().Should().NotBeNullOrWhiteSpace();
        metadata.GetProperty("workTypes").EnumerateArray().Select(kind => kind.GetString()).Should().Contain("capture");
        metadata.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("ready");
        metadata.GetProperty("configuration").GetProperty("scopeSchema").GetProperty("properties").GetProperty("url")
            .GetProperty("format").GetString().Should().Be("uri");
    }

    [Fact]
    public async Task Capabilities_ShouldReportUnavailable_WhenTheRuntimeHasNoImplementation()
    {
        // The host registers a reader for every family it ships (Instagram, disabled); none covers YouTube.
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var declarer = new HostSourceDeclarer(fixture.Host.Services);
        var source = (await declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = (ContentSourceSpecs.Web("youtube.com") with { PlatformInstanceType = PlatformInstanceType.YouTube, Url = new Uri("https://www.youtube.com/@wowtwo") }) with { ContentPublisherKey = await declarer.PublisherKeyAsync("youtube.com") },
        })).ValueOrThrow().Id;
        using var response = await admin.GetAsync($"/api/content-sources/{source}/capabilities");
        JsonElement metadata = await DataAsync(response);

        metadata.GetProperty("workTypes").GetArrayLength().Should().Be(0);
        metadata.GetProperty("configuration").GetProperty("readinessType").GetString().Should().Be("unavailable");
    }

    [Theory]
    [InlineData("/api/subscriptions", """{"selector":{"subjectTypes":["movie"]}}""")]
    [InlineData("/api/subscriptions", """{"selector":{"excludeTimeframes":["past,upcoming"]}}""")]
    [InlineData("/api/subscriptions/preview", """{"selector":{"excludeTimeframes":[1]}}""")]
    public async Task PostSubscription_ShouldAnswer400Problem_WhenTheSelectorNamesNoValue(string path, string json)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);

        using var response = await PostAsync(client, path, json);

        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, body);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");
        body.Should().Contain("selector");
    }

    private static string Pipeline(string source) => $$"""
        {"contentSourceId":"{{source}}",
         "schedules":[{"type":"postPreviewCapture","modeType":"interval","every":"PT1H"}]}
        """;

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, string json) =>
        await client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue(body);
        return JsonDocument.Parse(body).RootElement.GetProperty("data").Clone();
    }

    private static async Task<string> TenantAsync(HttpClient client)
    {
        using var response = await PostAsync(client, "/api/tenants", $$"""{"slug":"tenant-{{Unique()}}","name":"Tenant"}""");

        return (await DataAsync(response)).GetProperty("id").GetString()!;
    }

    private Task<string> ContentSourceAsync() => fixture.DeclareContentSourceAsync($"site-{Unique()}.example");

    private static async Task<string> KeyAsync(HttpClient client, string tenant, params string[] scopes)
    {
        using var response = await PostAsync(client, $"/api/tenants/{tenant}/api-keys",
            JsonSerializer.Serialize(new { name = "program", scopes }));

        return (await DataAsync(response)).GetProperty("secret").GetString()!;
    }
}
