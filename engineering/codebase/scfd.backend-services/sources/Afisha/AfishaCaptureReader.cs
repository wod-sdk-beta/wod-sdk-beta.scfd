using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;

/// <summary>Discovers Afisha's visible category links and reads explicit event data from its public HTML.</summary>
public sealed partial class AfishaCaptureReader : ICaptureReader, IFetchDestinationPolicy, ILinkAvailabilityReader
{
    private const string ParserVersion = "afisha-html@4";

    /// <inheritdoc />
    public string Key => "afisha-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return destination.IsAbsoluteUri && destination.Scheme is ("http" or "https")
            && destination.IsDefaultPort && destination.UserInfo.Length == 0
            && AfishaUrls.IsHost(destination.IdnHost) && AfishaUrls.IsRussianPath(destination)
            && (destination.AbsolutePath is "/ru" or "/ru/"
                || AfishaUrls.IsArticle(destination) || AfishaUrls.IsCategory(destination));
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return IsAllowed(document.FinalUrl)
            && (document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true
                || document.ContentType is null && Encoding.UTF8.GetString(document.Body.Span).TrimStart().StartsWith('<'));
    }

    /// <inheritdoc />
    public bool CanCheck(FetchedDocument document)
    {
        return IsAllowed(document.RequestUrl) && AfishaUrls.IsArticle(document.RequestUrl);
    }

    /// <inheritdoc />
    public async Task<LinkObservation?> ReadAvailabilityAsync(
        FetchedDocument document,
        string externalKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        // Only the requested article's own page answers for it; a redirect elsewhere proves nothing.
        string requested = AfishaUrls.Identity(document.RequestUrl);

        if (!CanCheck(document) || !IsAllowed(document.FinalUrl) || AfishaUrls.Identity(document.FinalUrl) != requested)
            return null;
        if (document.StatusCode is 404 or 410)
            return new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_" + document.StatusCode, HttpStatus = document.StatusCode };
        if (document.StatusCode != 200)
            return null;

        IDocument html = await new HtmlParser().ParseDocumentAsync(Decode(document), cancellationToken);

        // A page whose canonical names another page of the Russian edition stands in for the article rather than showing it.
        if (AfishaUrls.Resolve(document.FinalUrl, html.QuerySelector("link[rel='canonical']")?.GetAttribute("href")) is { } canonical
            && AfishaUrls.IsRussianPath(canonical) && AfishaUrls.Identity(canonical) != requested)
            return null;

        Result<CaptureReadResult> read = await ReadAsync(document, cancellationToken);

        return read is Result<CaptureReadResult>.Success { Value.Captures: [{ } capture] } && capture.ExternalKey == requested
            ? new() { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 } : null;
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(document))
            return Result<CaptureReadResult>.Fail(AfishaTexts.NotPublicHtml.ToError(AppErrorType.SerializationFailed));

        IDocument html = await new HtmlParser().ParseDocumentAsync(Decode(document), cancellationToken);

        if (!AfishaUrls.IsArticle(document.FinalUrl))
        {
            IReadOnlyList<DiscoveredUrl> discovered = Discover(html, document.FinalUrl);

            // A real listing always links something: none means a script shell, a block page or changed markup.
            return discovered.Count > 0
                ? Result<CaptureReadResult>.Ok(new CaptureReadResult { Discovered = discovered, IsComplete = false })
                : Result<CaptureReadResult>.Fail(AfishaTexts.ListingWithoutLinks.ToError(AppErrorType.SerializationFailed));
        }

        JsonElement? material = AfishaEmbeddedData.Material(html);
        string? materialLocale = AfishaEmbeddedData.String(material, "locale");
        string? declaredLocale = string.IsNullOrWhiteSpace(materialLocale)
            ? html.DocumentElement?.GetAttribute("lang")?.Trim()
            : materialLocale.Trim();

        if (!string.IsNullOrEmpty(declaredLocale)
            && !declaredLocale.Equals(AfishaUrls.CollectedLocale, StringComparison.OrdinalIgnoreCase)
            && !declaredLocale.StartsWith(AfishaUrls.CollectedLocale + "-", StringComparison.OrdinalIgnoreCase))
            return Result<CaptureReadResult>.Fail(AfishaTexts.ArticleLanguageOther.ToError(AppErrorType.SerializationFailed));

        const string locale = AfishaUrls.CollectedLocale;

        JsonElement? original = AfishaEmbeddedData.Event(html);
        string title = Clean(AfishaEmbeddedData.String(material, "title") ?? html.QuerySelector("article h1, h1")?.TextContent);

        if (title.Length == 0)
            return Result<CaptureReadResult>.Fail(AfishaTexts.ArticleUntitled.ToError(AppErrorType.SerializationFailed));

        Uri? canonical = AfishaUrls.Resolve(document.FinalUrl, html.QuerySelector("link[rel='canonical']")?.GetAttribute("href"));
        if (canonical is null || !AfishaUrls.IsRussianPath(canonical) || !AfishaUrls.IsArticle(canonical))
            canonical = document.FinalUrl;
        string identity = AfishaUrls.Identity(canonical);
        string? body = AfishaEmbeddedData.Content(html, material);
        IElement? content = Content(html, body);
        string text = BodyText(content);
        string intro = Clean(AfishaEmbeddedData.String(material, "intro"));
        if (text.Length == 0)
            text = intro;
        string[] paragraphs = content?.QuerySelectorAll("p,li").Select(element => Text(element)).Where(value => value.Length > 0).ToArray() ?? [];
        var (media, eventImages) = Images(html, content, document.FinalUrl, original);
        var (eventNode, evidence) = AfishaEventProjector.Project(
            original,
            material,
            title,
            text,
            locale,
            identity,
            paragraphs,
            eventImages);
        string[] sourceTags = material is { } source && source.TryGetProperty("tags", out JsonElement tags)
            && tags.ValueKind == JsonValueKind.Array
            ? tags.EnumerateArray().Where(tag => tag.ValueKind == JsonValueKind.String)
                .Select(tag => tag.GetString()!).Distinct(StringComparer.Ordinal).ToArray() : [];
        string[] contacts = content?.QuerySelectorAll("a[href]")
            .Select(anchor => anchor.GetAttribute("href")!)
            .Where(href => href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase)
                || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            .Select(href => Uri.UnescapeDataString(href[(href.IndexOf(':') + 1)..].Split('?')[0])).ToArray() ?? [];
        JsonElement metadata = JsonSerializer.SerializeToElement(new
        {
            reader = "page", title, text, afisha = evidence,
            source = "afisha-uz", canonical = identity, sourceTags, contacts,
            sourceFields = new
            {
                schema = "afisha.material.v1", parserVersion = ParserVersion,
                fields = material, contentHtml = body, originalEvent = original,
            },
        });
        IReadOnlyList<JsonElement> structured = eventNode is { } node ? [node, metadata] : [metadata];
        IReadOnlyList<CaptureLink> links = Links(content, document.FinalUrl);
        // Native counters and Flight reference IDs are snapshot evidence, not semantic content changes.
        string projection = JsonSerializer.Serialize(new
        {
            parserVersion = ParserVersion, canonical = identity, title, text, locale,
            eventNode, evidence, sourceTags, contacts, links, media,
        });
        DateTimeOffset? published = Timestamp(AfishaEmbeddedData.String(material, "publishedAt")
            ?? html.QuerySelector("meta[property='article:published_time']")?.GetAttribute("content")
            ?? html.QuerySelector("article time[datetime]")?.GetAttribute("datetime"));
        var warnings = new List<string>();
        if (material is null)
            warnings.Add("source_material_missing");
        if (body is null && AfishaEmbeddedData.String(material, "content")?.StartsWith('$') == true)
            warnings.Add("source_content_reference_unresolved");
        if (eventNode is { } projected && !projected.TryGetProperty("startDate", out _))
            warnings.Add("event_date_unknown");
        if (evidence.GetProperty("recordKind").GetString() == "article")
            warnings.Add("editorial_or_reportage");
        var capture = new Capture
        {
            ExternalKey = identity, Url = identity, OriginKey = identity,
            RequestUrl = document.RequestUrl.AbsoluteUri, FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode, CapturedAtUtc = document.FetchedAtUtc, ContentType = document.ContentType,
            Body = document.Body, ContentProjection = projection, Locale = locale, PublishedAtUtc = published,
            Structured = structured, Links = links, Media = media, Warnings = warnings,
        };
        return Result<CaptureReadResult>.Ok(new CaptureReadResult { Captures = [capture], IsComplete = false });
    }

    private static IReadOnlyList<DiscoveredUrl> Discover(IDocument html, Uri basis)
    {
        // A section's listing leads only to its own category; the locale home page leads to every section.
        string? section = AfishaUrls.Section(basis);
        var targets = new Dictionary<string, DiscoveredUrl>(StringComparer.Ordinal);
        foreach (IElement anchor in html.QuerySelectorAll("a[href]"))
        {
            Uri? url = AfishaUrls.Resolve(basis, anchor.GetAttribute("href"));

            if (url is null || !AfishaUrls.IsRussianPath(url))
                continue;

            if (AfishaUrls.IsArticle(url))
            {
                string identity = AfishaUrls.Identity(url);
                targets.TryAdd(identity, new DiscoveredUrl { Url = identity, ExternalKey = identity });
            }
            else if (AfishaUrls.Section(url) is { } category && (section is null || category == section)
                && !string.Equals(url.AbsolutePath.TrimEnd('/'), basis.AbsolutePath.TrimEnd('/'), StringComparison.Ordinal))
            {
                string listing = AfishaUrls.Identity(url);
                targets.TryAdd(listing, new DiscoveredUrl { Url = listing, IsListing = true });
            }
        }

        return targets.Values.ToArray();
    }

    private static IElement? Content(IDocument html, string? body)
    {
        if (body is not null)
            return new HtmlParser().ParseDocument(body).Body;

        IElement? content = html.QuerySelector("article [class*='content_content__'], article [data-content]");

        if (content is not null)
            return content;

        IElement? article = html.QuerySelector("article");

        if (article is null)
            return null;

        var copy = (IElement)article.Clone();
        foreach (IElement element in copy.QuerySelectorAll("script,style,nav,aside,footer,h1,time,[data-schedule],button"))
            element.Remove();

        return copy;
    }

    private static IReadOnlyList<CaptureLink> Links(IElement? content, Uri basis)
    {
        return content?.QuerySelectorAll("a[href]").Select(element => new
        {
            Element = element,
            Url = WebUrl(basis, element.GetAttribute("href")),
        }).Where(item => item.Url is not null).Select(item => new CaptureLink
        {
            Url = item.Url!, Text = Clean(item.Element.TextContent), Rel = item.Element.GetAttribute("rel"),
        }).DistinctBy(item => item.Url).ToArray() ?? [];
    }

    /// <summary>Lists the page's pictures once each at their largest size, in the order they first appear.</summary>
    /// <returns>The media, and the addresses the event names instead of its own, or null to keep its own.</returns>
    private static (IReadOnlyList<CaptureMedia> Media, string[]? EventImages) Images(
        IDocument html,
        IElement? content,
        Uri basis,
        JsonElement? original)
    {
        var urls = html.QuerySelectorAll("article img[src]").Select(element => WebUrl(basis, element.GetAttribute("src"))).ToList();
        if (content is not null)
            urls.AddRange(content.QuerySelectorAll("img[src]").Select(element => WebUrl(basis, element.GetAttribute("src"))));
        urls.Add(WebUrl(basis, html.QuerySelector("meta[property='og:image']")?.GetAttribute("content")));

        string[] shown = urls.OfType<string>().ToArray();
        string[] stated = StatedImages(original, basis).Distinct(StringComparer.Ordinal).ToArray();
        Dictionary<string, string> largest = shown.Concat(stated)
            .GroupBy(url => AfishaUrls.Picture(url).Key, StringComparer.Ordinal)
            .ToDictionary(sizes => sizes.Key, sizes => sizes.MaxBy(url => AfishaUrls.Picture(url).SizeRank)!, StringComparer.Ordinal);
        CaptureMedia[] media = shown.Select(url => AfishaUrls.Picture(url).Key).Distinct(StringComparer.Ordinal)
            .Select((key, index) => new CaptureMedia { Url = largest[key], Type = MediaType.Image, Position = index }).ToArray();
        // The post also takes the event's pictures: another size of one of the page's would reach it as a second picture.
        string[] named = stated.Select(url => largest[AfishaUrls.Picture(url).Key]).Distinct(StringComparer.Ordinal).ToArray();

        return (media, named.SequenceEqual(stated, StringComparer.Ordinal) ? null : named);
    }

    /// <summary>Reads the addresses of the event's <c>image</c>: a string, an object, or a list of either.</summary>
    private static IEnumerable<string> StatedImages(JsonElement? original, Uri basis)
    {
        if (original is not { ValueKind: JsonValueKind.Object } node || !node.TryGetProperty("image", out JsonElement image))
            return [];

        return (image.ValueKind == JsonValueKind.Array ? image.EnumerateArray().ToArray() : [image])
            .Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()
                : AfishaEmbeddedData.String(item, "url") ?? AfishaEmbeddedData.String(item, "contentUrl"))
            .Where(raw => !string.IsNullOrWhiteSpace(raw))
            .Select(raw => WebUrl(basis, raw))
            .OfType<string>();
    }

    private static string? WebUrl(Uri basis, string? raw)
    {
        if (raw is null || !Uri.TryCreate(basis, raw, out Uri? uri) || uri.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(uri.UserInfo))
            return null;

        var builder = new UriBuilder(uri) { Fragment = string.Empty };
        if (builder.Query.Length > 1)
            builder.Query = string.Join('&', builder.Query[1..].Split('&').Where(part =>
            {
                string key = Uri.UnescapeDataString(part.Split('=', 2)[0]);
                return !key.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("fbclid", StringComparison.OrdinalIgnoreCase)
                    && !key.Equals("gclid", StringComparison.OrdinalIgnoreCase);
            }).Order(StringComparer.Ordinal));

        return builder.Uri.AbsoluteUri;
    }

    private static string Decode(FetchedDocument document)
    {
        Encoding encoding = Encoding.UTF8;
        if (!string.IsNullOrWhiteSpace(document.Charset))
        {
            try { encoding = Encoding.GetEncoding(document.Charset.Trim('"', '\'')); }
            catch (ArgumentException) { /* Unknown character sets fall back to UTF-8. */ }
        }

        return encoding.GetString(document.Body.Span).TrimStart('\uFEFF');
    }

    private static DateTimeOffset? Timestamp(string? value)
    {
        return WoD.Sdk.Beta.Be.Scfd.Sources.ContentSourcePostDates.Instant(value);
    }

    private static string Text(INode? node)
    {
        if (node is null)
            return string.Empty;

        return Clean(string.Join(' ', TextNodes(node)));
    }

    private static string BodyText(INode? node)
    {
        if (node is null)
            return string.Empty;

        return string.Join('\n', string.Join(' ', BodyParts(node)).Split('\n')
            .Select(Clean).Where(line => line.Length > 0));
    }

    private static IEnumerable<string> BodyParts(INode node)
    {
        if (node is IText text)
            yield return text.Data;
        else if (node is not IElement element || element.LocalName is not ("script" or "style" or "noscript" or "template"))
        {
            bool block = node is IElement blockElement
                && blockElement.LocalName is "p" or "li" or "blockquote" or "h2" or "h3" or "h4" or "br";
            if (block)
                yield return "\n";
            foreach (INode child in node.ChildNodes)
                foreach (string value in BodyParts(child))
                    yield return value;
            if (block)
                yield return "\n";
        }
    }

    private static IEnumerable<string> TextNodes(INode node)
    {
        if (node is IText text)
            yield return text.Data;
        else if (node is not IElement element || element.LocalName is not ("script" or "style" or "noscript" or "template"))
            foreach (INode child in node.ChildNodes)
                foreach (string value in TextNodes(child))
                    yield return value;
    }

    private static string Clean(string? value)
    {
        return Space().Replace(value ?? string.Empty, " ").Trim().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Space();
}
