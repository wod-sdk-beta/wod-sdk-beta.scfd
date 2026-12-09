using System.Net;
using System.Text;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.Mvc.Testing;
using Scfd.Api;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.E2E;

/// <summary>Boots the API on Kestrel over its own database, since the in-memory test server enforces no request body
/// limit.</summary>
public sealed class KestrelApiFixture : IAsyncLifetime
{
    /// <summary>Gets the API host listening on a free local port.</summary>
    public WebApiTestHost<Program> Host { get; private set; } = null!;

    async Task IAsyncLifetime.InitializeAsync()
    {
        Host = ScfdApiFixture.CreateHost((await PostgresServer.SharedAsync()).NewDatabase("size_limits"));
        Host.UseKestrel(0);
        Host.StartServer();
    }

    async Task IAsyncLifetime.DisposeAsync() => await Host.DisposeAsync();
}

/// <summary>Checks the request body limits the routes declare, over Kestrel: one byte over the limit is refused before
/// the action runs, and a body exactly at the limit gets the route's usual answer. <c>POST api/posts/captures</c> declares
/// no limit yet, so it has no case here until one is set.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RequestSizeLimitTests(KestrelApiFixture fixture) : IClassFixture<KestrelApiFixture>
{
    private const string PostSource = "00000000-0000-0000-0000-000000000001";
    private const int QueryLimit = 16_384;
    private const int ListingLimit = 131_072;

    [Theory]
    [InlineData("/api/post-sources/" + PostSource + "/posts/query", QueryLimit)]
    [InlineData("/api/post-sources/" + PostSource + "/processed/query", QueryLimit)]
    [InlineData("/api/marketplace/olx/searches/rentals/listings", ListingLimit)]
    public async Task Post_ShouldRefuseTheBody_WhenItIsOneByteOverTheLimit(string path, int limit)
    {
        using var client = Client();

        using var response = await client.PostAsync(path, Body(limit + 1));

        // Kestrel refuses the body with 413, but the API's error handler answers it as 500 Unexpected. Tighten this to 413
        // alone once core maps BadHttpRequestException to its status. A removed or raised limit lets the body reach the
        // action, which answers its usual status (see the case below), so this turns red.
        response.StatusCode.Should().BeOneOf(HttpStatusCode.RequestEntityTooLarge, HttpStatusCode.InternalServerError);
    }

    [Theory]
    [InlineData("/api/post-sources/" + PostSource + "/posts/query", QueryLimit, HttpStatusCode.NotFound)]
    [InlineData("/api/post-sources/" + PostSource + "/processed/query", QueryLimit, HttpStatusCode.NotFound)]
    [InlineData("/api/marketplace/olx/searches/rentals/listings", ListingLimit, HttpStatusCode.BadRequest)]
    public async Task Post_ShouldReachTheAction_WhenTheBodyIsExactlyAtTheLimit(string path, int limit, HttpStatusCode usual)
    {
        using var client = Client();

        using var response = await client.PostAsync(path, Body(limit));

        // The usual answer to this body, read from the code, neither 413 nor 500:
        // - both source queries: the padding binds to a query of defaults (PostSourcePostQuery and PostSourceProcessedQuery have no
        //   required member, and the SDK's wire options ignore an unknown property), and the unknown source is
        //   RegistrationErrors.PostSourceNotFound, a 404 (packages/Module/ApiOperations/Sources/Handlers/PostSourceOverviewRequestHandler.cs:124-127);
        // - the listing import: [ApiController] (service/Scfd.Api/Marketplace/MarketplaceController.cs:18) refuses the body
        //   with 400 before the action, as the import's non-nullable ExternalId, Url and Title are absent
        //   (sources/Module/Marketplace/MarketplaceListingImport.cs:15-16).
        response.StatusCode.Should().Be(usual, "a body at the limit reaches the route, so the limit is not lower than declared");
    }

    /// <summary>Creates an operator client over the socket; it names <c>localhost</c>, a host the target allows.</summary>
    private HttpClient Client()
    {
        var client = fixture.Host.CreateClient();
        client.DefaultRequestHeaders.Host = "localhost";
        client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, ScfdApiFixture.OperatorKey);
        return client;
    }

    /// <summary>Builds a JSON body of exactly <paramref name="bytes"/> bytes: one property padded to the size.</summary>
    private static StringContent Body(int bytes)
    {
        const string prefix = "{\"padding\":\"";
        const string suffix = "\"}";
        var content = new StringContent(prefix + new string('x', bytes - prefix.Length - suffix.Length) + suffix, Encoding.UTF8, "application/json");

        content.Headers.ContentLength.Should().Be(bytes);

        return content;
    }
}
