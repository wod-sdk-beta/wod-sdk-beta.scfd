using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AwesomeAssertions;

namespace ScfdSources.Tests.E2E;

/// <summary>Reads the field errors of a refused request.</summary>
internal static class FieldErrorAnswers
{
    /// <summary>Sends a body and gives the field, code and message of each error its 400 answer names.</summary>
    /// <param name="client">The client that calls the host.</param>
    /// <param name="method">The request's method.</param>
    /// <param name="path">The request's path.</param>
    /// <param name="body">The request's body.</param>
    /// <param name="language">The <c>Accept-Language</c> the request asks for, or none.</param>
    internal static async Task<(string Property, string Code, string Message)[]> FieldErrorsAsync(
        this HttpClient client,
        HttpMethod method,
        string path,
        object body,
        string? language)
    {
        using var request = new HttpRequestMessage(method, path) { Content = JsonContent.Create(body) };
        if (language is not null)
            request.Headers.Add("Accept-Language", language);
        using var response = await client.SendAsync(request);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, text);
        using var problem = JsonDocument.Parse(text);

        return [.. problem.RootElement.GetProperty("errors").EnumerateArray().Select(error => (
            error.GetProperty("property").GetString()!, error.GetProperty("code").GetString()!, error.GetProperty("message").GetString()!))];
    }
}
