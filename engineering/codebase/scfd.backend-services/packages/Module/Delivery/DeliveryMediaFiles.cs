using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Media;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery;

/// <summary>Fills each <c>media[]</c> image's <c>fileRef</c> in a rendered payload with its Files copy's id.</summary>
/// <remarks>Runs at pull time, since the copy follows storage; an image with no copy keeps null.</remarks>
internal static class DeliveryMediaFiles
{
    private const string FileRefKey = "fileRef";

    /// <summary>Reads the copied file of every (post, image URL) the events' payloads name.</summary>
    /// <param name="connection">An open connection.</param>
    /// <param name="subscriptionId">The subscription whose events these are.</param>
    /// <param name="events">The events of one page.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns>The copied file by post and URL; empty when no image has a copy.</returns>
    public static async Task<IReadOnlyDictionary<(Guid PostId, string Url), Guid>> ReadAsync(
        NpgsqlConnection connection,
        Guid subscriptionId,
        IEnumerable<DeliveryEvent> events,
        CancellationToken ct)
    {
        var posts = new HashSet<Guid>();
        var urls = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in events)
            if (item is { PostId: { } post, Data: { } data } && Pending(data).ToList() is { Count: > 0 } wanted)
            {
                posts.Add(post);
                urls.UnionWith(wanted);
            }
        if (posts.Count == 0) return new Dictionary<(Guid, string), Guid>();

        return await PostgresContentSourceAssetRepository.ReadCopiedFilesAsync(connection, subscriptionId, posts.ToArray(), urls.ToArray(), ct);
    }

    /// <summary>Returns the payload with each image's copied file id set, or null when none changes.</summary>
    /// <param name="data">The rendered payload.</param>
    /// <param name="postId">The post the payload renders.</param>
    /// <param name="files">The copied files by post and URL.</param>
    public static JsonElement? Apply(
        JsonElement data,
        Guid postId,
        IReadOnlyDictionary<(Guid PostId, string Url), Guid> files)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("media", out var media) || media.ValueKind != JsonValueKind.Array)
            return null;

        var changed = false;
        var items = new List<Dictionary<string, JsonElement>>();
        foreach (var item in media.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
                return null;

            var values = item.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());
            if (IsPending(item, out var url) && files.TryGetValue((postId, url), out var file))
            {
                values[FileRefKey] = JsonSerializer.SerializeToElement(file.ToString("D"));
                changed = true;
            }
            items.Add(values);
        }

        if (!changed) return null;

        var rebuilt = data.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.Clone());
        rebuilt["media"] = JsonSerializer.SerializeToElement(items);
        return JsonSerializer.SerializeToElement(rebuilt);
    }

    /// <summary>Lists the source URLs of the payload's images that carry no stored copy yet.</summary>
    private static IEnumerable<string> Pending(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("media", out var media) || media.ValueKind != JsonValueKind.Array)
            yield break;

        foreach (var item in media.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Object && IsPending(item, out var url))
                yield return url;
    }

    /// <summary>Whether the item is an image with a source URL and no copy named yet.</summary>
    private static bool IsPending(JsonElement item, out string url)
    {
        url = string.Empty;

        if (!item.TryGetProperty("type", out var mediaType) || mediaType.ValueKind != JsonValueKind.String
            || !string.Equals(mediaType.GetString(), "image", StringComparison.OrdinalIgnoreCase)
            || !item.TryGetProperty("url", out var source) || source.ValueKind != JsonValueKind.String
            || source.GetString() is not { Length: > 0 } text
            || item.TryGetProperty(FileRefKey, out var existing) && existing.ValueKind is not JsonValueKind.Null)
            return false;

        url = text;
        return true;
    }
}
