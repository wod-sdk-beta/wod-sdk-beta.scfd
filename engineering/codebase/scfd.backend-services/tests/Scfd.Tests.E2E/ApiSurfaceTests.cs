using System.Net;
using AwesomeAssertions;

namespace Scfd.Tests.E2E;

/// <summary>Checks that an unmatched API route answers the API's own status, never the console's page.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class ApiSurfaceTests(ScfdApiFixture fixture)
{
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized)]
    [InlineData(ScfdApiFixture.OperatorKey, HttpStatusCode.NotFound)]
    public async Task Get_ShouldAnswerJsonNotTheAppShell_WhenAnApiRouteDoesNotExist(string? apiKey, HttpStatusCode expected)
    {
        using var client = fixture.CreateClient(apiKey);

        using var response = await client.GetAsync("/api/does-not-exist");

        response.StatusCode.Should().Be(expected);
        (response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
        (await response.Content.ReadAsStringAsync()).Should().NotContain("<div id=\"root\">");
    }
}
