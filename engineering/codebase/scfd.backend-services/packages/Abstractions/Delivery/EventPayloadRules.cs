using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Builds the <c>wod.event.v1</c> payload from an event projection and the stored post; pure.</summary>
/// <remarks>The module and the fake share it, so a consumer test reads the fields production sends.</remarks>
internal static class EventPayloadRules
{
    private static readonly (string Source, string Target)[] PostFields =
        [("id", "postId"), ("revision", "revision"), ("status", "status"), ("links", "links"), ("fieldSources", "fieldSources"), ("mergedInto", "mergedInto")];

    /// <summary>Returns the projection with the post's own fields and the newest capture behind it.</summary>
    /// <param name="projection">The event projection of the post's content.</param>
    /// <param name="post">The post as the log stores it.</param>
    internal static JsonElement Render(JsonElement projection, JsonElement post)
    {
        var values = projection.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());
        if (values.TryGetValue("links", out var contentLinks)) values["contentLinks"] = contentLinks;
        foreach (var (source, target) in PostFields)
            if (post.TryGetProperty(source, out var value)) values[target] = value.Clone();
        if (post.TryGetProperty("links", out var links) && Capture(links) is { } capture) values["capture"] = capture;

        return JsonSerializer.SerializeToElement(values);
    }

    /// <summary>Names the newest capture behind the revision: its id, time and URL.</summary>
    private static JsonElement? Capture(JsonElement links)
    {
        if (links.ValueKind != JsonValueKind.Array) return null;

        var newest = links.EnumerateArray()
            .Where(link => link.ValueKind == JsonValueKind.Object
                && link.TryGetProperty("captureId", out var id) && id.ValueKind == JsonValueKind.String
                && link.TryGetProperty("capturedAtUtc", out var at) && at.ValueKind == JsonValueKind.String)
            .OrderByDescending(link => link.GetProperty("capturedAtUtc").GetDateTimeOffset())
            .Cast<JsonElement?>()
            .FirstOrDefault();
        return newest is not { } link ? null : JsonSerializer.SerializeToElement(new
        {
            captureId = link.GetProperty("captureId").GetString(),
            capturedAtUtc = link.GetProperty("capturedAtUtc").GetString(),
            url = link.TryGetProperty("url", out var url) ? url.GetString() : null,
        });
    }
}
