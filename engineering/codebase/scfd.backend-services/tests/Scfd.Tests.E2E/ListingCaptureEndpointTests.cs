using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;

namespace Scfd.Tests.E2E;

/// <summary>The capture route refuses a listing whose enum field holds no single name.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class ListingCaptureEndpointTests(ScfdApiFixture fixture)
{
    [Theory]
    [InlineData("""{"schema":"wod.listing.v1","property":{"type":1},"unit":{}}""")]
    [InlineData("""{"schema":"wod.listing.v1","property":{},"unit":{},"offers":[{"transactionType":0}]}""")]
    [InlineData("""{"schema":"wod.listing.v1","property":{"type":"apartment,house"},"unit":{}}""")]
    public async Task Capture_ShouldAnswerBadRequestAndStoreNothing_WhenAListingEnumFieldHoldsNoSingleName(string refused)
    {
        const string Named = """{"schema":"wod.listing.v1","property":{"type":"apartment"},"unit":{"rooms":2}}""";
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var host = $"listing-{Guid.NewGuid():N}.example";
        var contentSourceId = await fixture.DeclareContentSourceAsync(host);
        var url = $"https://{host}/flat";

        object Capture(string listing) => new
        {
            contentSourceId,
            capture = new
            {
                externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = ScfdApiFixture.StartsAt,
                body = Convert.ToBase64String(Encoding.UTF8.GetBytes("Flat")), contentProjection = "Flat", contentType = "text/plain",
            },
            envelope = new
            {
                schema = "wod.post.v1", type = "listing", title = "Flat", text = "Flat", media = Array.Empty<object>(),
                extras = new { listing = JsonSerializer.Deserialize<JsonElement>(listing) },
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1" },
            },
        };

        using var response = await client.PostAsJsonAsync("/api/posts/captures", Capture(refused));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        var saved = await DataAsync(await client.PostAsJsonAsync("/api/posts/captures", Capture(Named)));
        saved.GetProperty("isUpdated").GetBoolean().Should().BeTrue();
        saved.GetProperty("post").GetProperty("revision").GetInt32().Should().Be(1);
    }

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var content = await response.Content.ReadAsStringAsync();

            response.IsSuccessStatusCode.Should().BeTrue(content);

            return JsonDocument.Parse(content).RootElement.GetProperty("data").Clone();
        }
    }
}
