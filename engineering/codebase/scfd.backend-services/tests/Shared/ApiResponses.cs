using System.Text.Json;
using AwesomeAssertions;

namespace Scfd.Tests.Shared;

/// <summary>Reads the answers of a host's API in a test.</summary>
public static class ApiResponses
{
    /// <summary>Checks that a request succeeded and returns the <c>data</c> of its envelope.</summary>
    /// <param name="response">The host's answer; the assertion prints its body on a failure.</param>
    public static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue(body);
        using var document = JsonDocument.Parse(body);

        return document.RootElement.GetProperty("data").Clone();
    }
}
