using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Reads RSS, Atom and JSON Feed, retaining each item's own identity and content projection.</summary>
public sealed class FeedCaptureReader : ICaptureReader
{
    private const string JsonFeedMediaType = "application/feed+json";

    /// <inheritdoc />
    public string Key => "feed";

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        if (IsAdvertisingJsonFeed(document)) return true;

        string body = ReaderSupport.Decode(document);
        if (IsGenericJsonObject(document, body))
        {
            try
            {
                using var json = JsonDocument.Parse(body);
                return HasJsonFeedVersion(json.RootElement);
            }
            catch (JsonException) { return false; }
        }

        try { return ReaderSupport.Xml(body).Root?.Name.LocalName is "rss" or "feed" or "RDF"; }
        catch (XmlException) { return false; }
    }

    /// <inheritdoc />
    public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        string body = ReaderSupport.Decode(document);
        if (IsAdvertisingJsonFeed(document) || IsGenericJsonObject(document, body))
            return Task.FromResult(ReadJsonFeed(document, body, cancellationToken));

        try
        {
            var xml = ReaderSupport.Xml(body);

            if (xml.Root?.Name.LocalName is not ("rss" or "feed" or "RDF")) return Task.FromResult(ReaderSupport.NotValid("RSS or Atom"));

            var captures = new List<Capture>();
            var locale = xml.Root.Attribute(XNamespace.Xml + "lang")?.Value
                ?? xml.Descendants().FirstOrDefault(element => element.Name.LocalName == "language")?.Value;
            foreach (var item in xml.Descendants().Where(element => element.Name.LocalName is "item" or "entry"))
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? Value(params string[] names)
                {
                    return item.Elements().FirstOrDefault(element => names.Contains(element.Name.LocalName))?.Value;
                }

                var link = item.Elements().FirstOrDefault(element => element.Name.LocalName == "link"
                    && (element.Attribute("rel") is null || element.Attribute("rel")?.Value == "alternate"));
                var url = ReaderSupport.Url(document.FinalUrl, link?.Attribute("href")?.Value ?? link?.Value);
                var identity = Value("guid", "id") ?? url;

                if (identity is null) continue;

                var absoluteId = Uri.TryCreate(identity, UriKind.Absolute, out var idUri) && idUri.Scheme is "http" or "https" or "urn"
                    ? identity : null;
                var origin = url ?? absoluteId;
                url ??= absoluteId is not null ? ReaderSupport.Url(document.FinalUrl, absoluteId) : null;
                url ??= document.FinalUrl.AbsoluteUri + "#item-" + Uri.EscapeDataString(identity);
                var title = ReaderSupport.HtmlText(Value("title"));
                var text = ReaderSupport.HtmlText(Value("encoded", "content", "description", "summary"));
                var published = Value("published", "pubDate", "date");
                var author = item.Elements().FirstOrDefault(element => element.Name.LocalName == "author");
                var authorName = author?.Elements().FirstOrDefault(element => element.Name.LocalName == "name")?.Value
                    ?? author?.Value ?? Value("creator");
                var media = item.Descendants().Where(element => element.Name.LocalName is "enclosure" or "thumbnail"
                        || element.Name.LocalName == "content" && element.Attribute("url") is not null)
                    .Select(element => new { Url = ReaderSupport.Url(document.FinalUrl, element.Attribute("url")?.Value), Type = element.Attribute("type")?.Value })
                    .Where(value => value.Url is not null).Select((value, index) => new CaptureMedia
                    {
                        Url = value.Url!, Position = index, ContentType = value.Type,
                        Type = value.Type?.StartsWith("video/", StringComparison.OrdinalIgnoreCase) == true ? MediaType.Video : MediaType.Image,
                    }).ToList();
                var node = JsonSerializer.SerializeToElement(new { reader = "feed", title, text, author = authorName, published, id = identity });
                var projection = JsonSerializer.Serialize(new { title, text, published, author = authorName, media = media.Select(value => value.Url) });
                captures.Add(ReaderSupport.Capture(document, identity, url, projection, [node], origin, locale,
                    ReaderSupport.Timestamp(published), media, [new CaptureLink { Url = url }]));
            }

            // Most feeds are a moving window, so their missing entries do not prove deletion.
            return Task.FromResult(Result<CaptureReadResult>.Ok(new() { Captures = captures, IsComplete = false }));
        }
        catch (XmlException) { return Task.FromResult(ReaderSupport.NotValid("RSS or Atom")); }
    }

    private static bool IsAdvertisingJsonFeed(FetchedDocument document)
    {
        return string.Equals(document.ContentType, JsonFeedMediaType, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsGenericJsonObject(FetchedDocument document, string body)
    {
        return string.Equals(document.ContentType, "application/json", StringComparison.OrdinalIgnoreCase)
            && body.AsSpan().TrimStart().StartsWith("{", StringComparison.Ordinal);
    }

    private static bool HasJsonFeedVersion(JsonElement root)
    {
        return ReaderSupport.String(root, "version") is "https://jsonfeed.org/version/1"
            or "https://jsonfeed.org/version/1.1";
    }

    private static Result<CaptureReadResult> ReadJsonFeed(
        FetchedDocument document,
        string body,
        CancellationToken cancellationToken)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            if (!HasJsonFeedVersion(root) || !root.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return ReaderSupport.NotValid("JSON Feed");

            string? feedLanguage = ReaderSupport.String(root, "language");
            string? feedAuthor = JsonAuthor(root);
            var captures = new List<Capture>();

            foreach (var item in items.EnumerateArray())
            {
                cancellationToken.ThrowIfCancellationRequested();

                string? identity = ReaderSupport.String(item, "id");
                if (string.IsNullOrWhiteSpace(identity)) continue;

                string? origin = ReaderSupport.Url(document.FinalUrl, ReaderSupport.String(item, "url"))
                    ?? ReaderSupport.Url(document.FinalUrl, ReaderSupport.String(item, "external_url"));
                string url = origin ?? document.FinalUrl.AbsoluteUri + "#item-" + Uri.EscapeDataString(identity);
                string title = ReaderSupport.Text(ReaderSupport.String(item, "title"));
                string? plainText = ReaderSupport.String(item, "content_text");
                string? html = ReaderSupport.String(item, "content_html");
                string text = plainText is null && html is not null
                    ? ReaderSupport.HtmlText(html) : ReaderSupport.Text(plainText ?? ReaderSupport.String(item, "summary"));
                string? author = JsonAuthor(item) ?? feedAuthor;
                string? locale = ReaderSupport.String(item, "language") ?? feedLanguage;
                string? published = ReaderSupport.String(item, "date_published");
                string? image = ReaderSupport.Url(document.FinalUrl, ReaderSupport.String(item, "image"));
                IReadOnlyList<CaptureMedia> media = image is null ? [] : [new() { Url = image, Type = MediaType.Image }];

                var node = JsonSerializer.SerializeToElement(new { reader = "feed", title, text, author, published, id = identity });
                var projection = JsonSerializer.Serialize(new { title, text, published, author, locale, url, image });
                captures.Add(ReaderSupport.Capture(document, identity, url, projection, [node], origin, locale,
                    ReaderSupport.Timestamp(published), media, [new CaptureLink { Url = url }]));
            }

            // Like RSS and Atom, this page is a window. Absence supplies no deletion evidence.
            return Result<CaptureReadResult>.Ok(new() { Captures = captures, IsComplete = false });
        }
        catch (JsonException) { return ReaderSupport.NotValid("JSON Feed"); }
    }

    private static string? JsonAuthor(JsonElement node)
    {
        if (node.TryGetProperty("authors", out var authors) && authors.ValueKind == JsonValueKind.Array)
            foreach (var author in authors.EnumerateArray())
                if (ReaderSupport.String(author, "name") is { Length: > 0 } name)
                    return name;

        return node.TryGetProperty("author", out var legacyAuthor) ? ReaderSupport.String(legacyAuthor, "name") : null;
    }
}
