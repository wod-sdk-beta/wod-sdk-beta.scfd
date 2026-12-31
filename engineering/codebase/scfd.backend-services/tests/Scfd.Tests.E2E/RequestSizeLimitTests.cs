using System.Net;
using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Scfd.Api;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.E2E;

/// <summary>Boots the API on Kestrel over its own database, since the test server enforces no size limit.</summary>
public sealed class KestrelApiFixture : IAsyncLifetime
{
    /// <summary>Gets the API host listening on a free local port.</summary>
    public WebApiTestHost<Program> Host { get; private set; } = null!;

    private TestDatabase _database = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        _database = await ScfdTestDatabase.CreateMigratedAsync("size_limits");
        Host = ScfdApiFixture.CreateHost(_database);
        Host.UseKestrel(0);
        Host.StartServer();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await Host.DisposeAsync();
        await _database.DisposeAsync();
    }
}

/// <summary>Checks the request size limits over Kestrel: each route's body limit, and the longest runs query.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RequestSizeLimitTests(KestrelApiFixture fixture) : IClassFixture<KestrelApiFixture>
{
    private const string ContentSource = "00000000-0000-0000-0000-000000000001";
    private const int QueryLimit = 16_384;
    private const int ListingLimit = 131_072;

    [Theory]
    [InlineData("/api/content-sources/" + ContentSource + "/posts/query", QueryLimit)]
    [InlineData("/api/content-sources/" + ContentSource + "/processed/query", QueryLimit)]
    [InlineData("/api/marketplace/olx/searches/rentals/listings", ListingLimit)]
    public async Task Post_ShouldRefuseTheBody_WhenItIsOneByteOverTheLimit(string path, int limit)
    {
        using var client = Client();

        using var response = await client.PostAsync(path, Body(limit + 1));

        // Kestrel's 413 reaches the error handler as 500; tighten to 413 once core maps BadHttpRequestException.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.InternalServerError);
    }

    [Theory]
    [InlineData("/api/content-sources/" + ContentSource + "/posts/query", QueryLimit, HttpStatusCode.NotFound)]
    [InlineData("/api/content-sources/" + ContentSource + "/processed/query", QueryLimit, HttpStatusCode.NotFound)]
    [InlineData("/api/marketplace/olx/searches/rentals/listings", ListingLimit, HttpStatusCode.BadRequest)]
    public async Task Post_ShouldReachTheAction_WhenTheBodyIsExactlyAtTheLimit(
        string path,
        int limit,
        HttpStatusCode usual)
    {
        using var client = Client();

        using var response = await client.PostAsync(path, Body(limit));

        // The usual answer to this body is neither 413 nor 500: 404 for the source queries, 400 for the listing import.
        response.StatusCode.Should().Be(usual, "a body at the limit reaches the route, so the limit is not lower than declared");
    }

    [Theory]
    [InlineData(RunListConstants.MaxNamedPipelines, HttpStatusCode.NotFound)]
    [InlineData(RunListConstants.MaxNamedPipelines + 1, HttpStatusCode.BadRequest)]
    public async Task Get_ShouldReadTheRunsQuery_WhenItNamesTheMostPipelines(int count, HttpStatusCode answer)
    {
        using var client = Client();
        string named = string.Concat(Enumerable.Range(0, count).Select(_ => $"pipelineId={Guid.NewGuid():D}&"));

        using var response = await client.GetAsync($"/api/runs?{named}limit={RunListConstants.MaxLimit}");

        // The route answers for the unknown pipelines, or refuses one too many: neither is Kestrel's 414.
        response.StatusCode.Should().Be(answer);
    }

    /// <summary>Creates an operator client over the socket, naming <c>localhost</c>, which the target allows.</summary>
    private HttpClient Client()
    {
        var client = fixture.Host.CreateClient();
        client.DefaultRequestHeaders.Host = "localhost";
        client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, ScfdApiFixture.OperatorKey);
        return client;
    }

    /// <summary>Builds a JSON body of exactly <paramref name="bytes"/> bytes by padding one property.</summary>
    private static StringContent Body(int bytes)
    {
        const string prefix = "{\"padding\":\"";
        const string suffix = "\"}";
        var content = new StringContent(prefix + new string('x', bytes - prefix.Length - suffix.Length) + suffix, Encoding.UTF8, "application/json");

        content.Headers.ContentLength.Should().Be(bytes);

        return content;
    }
}
