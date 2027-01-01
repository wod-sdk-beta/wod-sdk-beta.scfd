using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

/// <summary>Reads OLX.uz captures: the listing's fields and its source-aware availability evidence.</summary>
public sealed partial class OlxCaptureReader : ICaptureReader, ILinkAvailabilityReader, IFetchDestinationPolicy, IFetchHtmlPrefixPolicy, IChallengeDetector
{
    private const string ParserVersion = "olx-html@2";
    private const string Site = "OLX";
    private static readonly string[] NativeFields =
    [
        "id", "category", "map", "isBusiness", "url", "createdTime", "lastRefreshTime", "validToTime", "isActive",
        "status", "params", "itemCondition", "price", "salary", "isJob", "photos", "location",
    ];
    private static readonly string[] StableNativeFields =
    [
        "category", "map", "isBusiness", "isActive", "status", "params", "itemCondition", "price", "salary", "isJob", "location",
    ];
    private static readonly HashSet<string> VolatileProjectionFields = new(StringComparer.Ordinal)
    {
        "lastRefreshTime", "validToTime", "priceValidUntil", "validThrough", "stats", "viewCount", "views",
    };

    /// <inheritdoc />
    public string Key => OlxConstants.SourceKey;

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return OlxUrls.IsPublic(destination);
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return OlxUrls.IsPublic(document.FinalUrl) && IsHtml(document);
    }

    /// <inheritdoc />
    public bool CanCheck(FetchedDocument document)
    {
        return OlxUrls.AdKey(document.RequestUrl) is not null;
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(document)) return Refused(PageTexts.PublicHtmlRequired.ToError(AppErrorType.SerializationFailed, [("site", "OLX Uzbekistan")]));

        IDocument html = await new HtmlParser().ParseDocumentAsync(Decode(document), cancellationToken);

        if (IsChallenge(html)) return Refused(PageTexts.ChallengedWithoutEvidence.ToError(AppErrorType.SerializationFailed, [("site", Site)]));

        string? key = OlxUrls.AdKey(document.FinalUrl);
        string? requestedKey = OlxUrls.AdKey(document.RequestUrl);

        if (requestedKey is not null && requestedKey != key) return Refused(OlxTexts.AdRedirected);
        if (key is null) return Discover(html, document.FinalUrl);

        JsonElement? native = OlxEmbeddedData.Ad(html);
        bool matchedNative = HasNativeIdentity(native, key);

        if (IsRemoved(html) || matchedNative && IsInactive(native)) return Refused(OlxTexts.AdUnavailable);

        foreach (IElement related in html.QuerySelectorAll("[data-testid='listing-grid'], [data-testid='ad-card'], article.property-card")) related.Remove();
        JsonElement? original = OlxEmbeddedData.Product(html, key);
        bool identified = original is { } product && Uri.TryCreate(OlxEmbeddedData.Text(product, "url"), UriKind.Absolute, out Uri? productUrl)
            && OlxUrls.AdKey(productUrl) == key;
        bool visible = html.QuerySelector("[data-testid='offer_title'], [data-testid='ad_description']") is not null;

        if (!identified && !matchedNative && !visible) return Refused(PageTexts.DetailUnidentified.ToError(AppErrorType.SerializationFailed));

        string? title = First(html, "[data-testid='offer_title'] h4, [data-cy='ad_title'], h1")
            ?? OlxEmbeddedData.Text(original, "name") ?? (matchedNative ? OlxEmbeddedData.Text(native, "title") : null);

        if (string.IsNullOrWhiteSpace(title)) return Refused(OlxTexts.AdUntitled);

        IElement? description = html.QuerySelector("[data-testid='ad_description'] > div:last-child");
        string? bodyHtml = description?.InnerHtml ?? OlxEmbeddedData.Text(original, "description")
            ?? (matchedNative ? OlxEmbeddedData.Text(native, "description") : null);
        IElement? body = bodyHtml is null ? null : new HtmlParser().ParseDocument(bodyHtml).Body;
        string text = body is null ? string.Empty : Lines(body);
        string? priceText = First(html, "[data-testid='ad-price-container'] h3, [data-testid='ad-price-container']");
        string? seller = First(html, "[data-testid='user-profile-user-name']");
        string? postedRaw = First(html, "[data-testid='ad-posted-at'], time[datetime]");
        DateTimeOffset? published = Timestamp(matchedNative ? OlxEmbeddedData.Text(native, "createdTime") : OlxEmbeddedData.Text(original, "datePosted"));
        Dictionary<string, string> attributes = Attributes(html);
        JsonElement? identifiedNative = matchedNative ? native : null;
        CaptureMedia[] media = Images(html, original, identifiedNative, document.FinalUrl);
        CaptureLink[] links = body?.QuerySelectorAll("a[href]").Select(anchor => new { anchor, url = Web(document.FinalUrl, anchor.GetAttribute("href")) })
            .Where(item => item.url is not null).Select(item => new CaptureLink { Url = item.url!, Text = Clean(item.anchor.TextContent) })
            .DistinctBy(link => link.Url).ToArray() ?? [];
        IElement? sellerPhones = html.QuerySelector("[data-testid='phones-container']");
        string[] contacts = ContactAddresses(body).Concat(ContactAddresses(sellerPhones))
            .ToArray();
        Uri? declared = OlxUrls.Resolve(document.FinalUrl, html.QuerySelector("link[rel='canonical']")?.GetAttribute("href"));
        string canonical = OlxUrls.DetailUrl(declared is not null && OlxUrls.AdKey(declared) == key ? declared : document.FinalUrl);
        JsonElement normalized = Product(original, title, text, canonical, seller, priceText, identifiedNative, media);
        string locale = html.DocumentElement?.GetAttribute("lang") ?? (document.FinalUrl.AbsolutePath.Contains("/oz/", StringComparison.Ordinal) ? "uz" : "ru");
        string? categoryPath = CategoryPath(html, document.FinalUrl, identifiedNative);
        var fields = new Dictionary<string, object?>
        {
            ["externalId"] = key, ["title"] = title, ["descriptionHtml"] = bodyHtml, ["priceText"] = priceText,
            ["postedAtText"] = postedRaw, ["sellerName"] = seller, ["attributes"] = attributes, ["originalProduct"] = original,
            ["categoryPath"] = categoryPath,
        };
        if (identifiedNative is { } ad)
            foreach (string name in NativeFields)
                if (ad.TryGetProperty(name, out JsonElement value)) fields[name] = value.Clone();
        JsonElement metadata = JsonSerializer.SerializeToElement(new
        {
            reader = "page", source = Key, title, text, author = seller, contacts,
            sourceFields = new { schema = OlxSourceFields.Schema, parserVersion = ParserVersion, fields },
        });
        var warnings = new List<string>();
        if (text.Length == 0) warnings.Add("description_not_published");
        if (!normalized.TryGetProperty("offers", out JsonElement normalizedOffer)
            || !decimal.TryParse(OlxEmbeddedData.Text(normalizedOffer, "price"), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal statedPrice)
            || statedPrice < 0) warnings.Add("price_not_extracted");
        if (media.Length == 0) warnings.Add("photos_not_extracted");
        else if (HasMissingGalleryPhotos(identifiedNative, original, media, document.FinalUrl)) warnings.Add("photos_incomplete");
        if (sellerPhones?.QuerySelector("[data-testid='show-phone']") is not null)
            warnings.Add("phone_reveal_required");
        if (published is null) warnings.Add("publication_time_unresolved");
        var capture = new Capture
        {
            ExternalKey = key, Url = canonical, OriginKey = "olx.uz:ad:" + key,
            RequestUrl = document.RequestUrl.AbsoluteUri, FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode, ContentType = document.ContentType, CapturedAtUtc = document.FetchedAtUtc,
            Body = document.Body, Locale = locale, PublishedAtUtc = published,
            Structured = [normalized, metadata], Media = media, Links = links, Warnings = warnings,
            ContentProjection = JsonSerializer.Serialize(new
            {
                parserVersion = ParserVersion, key, normalized = StableValue(normalized), attributes, published, links,
                categoryPath, priceText, facts = StableFacts(identifiedNative),
                contacts = contacts.Where(contact => !string.IsNullOrWhiteSpace(contact))
                    .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal),
            }),
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture], IsComplete = false });
    }

    private static IEnumerable<string> ContactAddresses(IElement? section)
    {
        if (section is null) return [];

        return section.QuerySelectorAll("a[href]").Select(anchor => anchor.GetAttribute("href")!)
            .Where(href => href.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) || href.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
            .Select(href => Uri.UnescapeDataString(href[(href.IndexOf(':') + 1)..].Split('?')[0]));
    }

    /// <inheritdoc />
    public async Task<LinkObservation?> ReadAvailabilityAsync(
        FetchedDocument document,
        string externalKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanCheck(document) || OlxUrls.AdKey(document.RequestUrl) != externalKey
            || OlxUrls.AdKey(document.FinalUrl) != externalKey) return null;
        if (document.StatusCode is 404 or 410)
            return new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_" + document.StatusCode, HttpStatus = document.StatusCode };
        if (!IsHtml(document) || !OlxUrls.IsHost(document.FinalUrl.IdnHost) || document.StatusCode != 200) return null;

        IDocument html = await new HtmlParser().ParseDocumentAsync(Decode(document), cancellationToken);

        if (IsChallenge(html)) return null;

        JsonElement? native = OlxEmbeddedData.Ad(html);
        bool matched = HasNativeIdentity(native, externalKey);
        bool isRemoved = IsRemoved(html) || matched && IsInactive(native);

        if (isRemoved)
        {
            if (matched && native!.Value.TryGetProperty("isActive", out JsonElement active) && active.ValueKind == JsonValueKind.True) return null;

            return new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = "soft_404", HttpStatus = 200 };
        }
        if (OlxUrls.AdKey(document.FinalUrl) != externalKey) return null;

        Result<CaptureReadResult> read = await ReadAsync(document, cancellationToken);

        return read is Result<CaptureReadResult>.Success { Value.Captures.Count: 1 }
            ? new() { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 } : null;
    }

    /// <inheritdoc />
    /// <remarks>Reads OLX's HTML only; its access challenge is a <c>Challenge</c> even at 200.</remarks>
    public ChallengeVerdict? Detect(ChallengeProbe probe)
    {
        ArgumentNullException.ThrowIfNull(probe);
        if (!OlxUrls.IsHost(probe.FinalUri.IdnHost) || !CanBeChallenge(probe)) return null;

        string? marker = ChallengeMarker(new HtmlParser().ParseDocument(probe.Body));

        return marker is null ? null
            : new() { OutcomeType = FetchOutcomeType.Challenge, Type = ChallengeType.CaptchaFriction, DetectorKey = Key, Evidence = marker };
    }

    private static bool CanBeChallenge(ChallengeProbe probe)
    {
        bool html = probe.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true || probe.Body.TrimStart().StartsWith('<');

        return html && (ChallengeWords().IsMatch(probe.Body) || probe.Body.Contains("challenge-form", StringComparison.OrdinalIgnoreCase)
            || probe.Body.Contains("cf-challenge-running", StringComparison.OrdinalIgnoreCase));
    }

    private static Result<CaptureReadResult> Discover(IDocument html, Uri basis)
    {
        IElement? grid = html.QuerySelector("[data-testid='listing-grid']");
        bool empty = html.QuerySelector("[data-testid='no-results'], [data-testid='no-search-results'], [data-testid='empty-state']") is not null;

        if (empty) return Result<CaptureReadResult>.Ok(new() { IsComplete = false });
        if (grid is null && !empty) return Refused(PageTexts.CatalogUnrecognized.ToError(AppErrorType.SerializationFailed));

        var ads = new Dictionary<string, DiscoveredUrl>(StringComparer.Ordinal);
        foreach (IElement anchor in grid?.QuerySelectorAll("a[href]").AsEnumerable() ?? Enumerable.Empty<IElement>())
        {
            Uri? url = OlxUrls.Resolve(basis, anchor.GetAttribute("href"));
            if (url is not null && OlxUrls.AdKey(url) is { } id)
                ads.TryAdd(id, new() { Url = OlxUrls.DetailUrl(url), ExternalKey = id });
        }

        if (ads.Count == 0 && !empty) return Refused(OlxTexts.CatalogWithoutAds);

        var targets = ads.Values.ToList();
        if (FindContinuation(html, basis) is { } continuation)
            targets.Add(new() { Url = continuation.Target.AbsoluteUri, IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = targets, IsComplete = false });
    }

    private static (IElement Anchor, Uri Target)? FindContinuation(IDocument html, Uri basis)
    {
        foreach (IElement anchor in html.QuerySelectorAll("a[data-testid='pagination-forward'], a[rel='next']"))
        {
            if (anchor.HasAttribute("disabled") || anchor.GetAttribute("aria-disabled") == "true"
                || anchor.ParentElement?.ClassList.Contains("disabled") == true)
                continue;
            if (OlxUrls.NextPage(basis, anchor.GetAttribute("href")) is { } next)
                return (anchor, next);
        }

        return null;
    }

    private static JsonElement Product(
        JsonElement? original,
        string title,
        string text,
        string url,
        string? seller,
        string? priceText,
        JsonElement? native,
        CaptureMedia[] media)
    {
        var product = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org", ["@type"] = "Product", ["name"] = title, ["description"] = text,
            ["url"] = url, ["image"] = media.Select(item => item.Url).ToArray(),
        };
        var fields = new Dictionary<string, object?>();
        if (original is { } node && node.TryGetProperty("offers", out JsonElement offer) && offer.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty property in offer.EnumerateObject()) fields[property.Name] = property.Value.Clone();
        if (!fields.ContainsKey("price") && priceText is not null)
        {
            Match match = VisiblePrice().Match(priceText);
            if (match.Success)
            {
                fields["price"] = match.Groups["amount"].Value.Replace(" ", string.Empty, StringComparison.Ordinal)
                    .Replace("\u00a0", string.Empty, StringComparison.Ordinal).Replace(',', '.');
                string unit = match.Groups["currency"].Value;
                // The shared currency rule reads codes, signs and conventional units; any other OLX unit is a som spelling.
                if (unit.Length > 0) fields["priceCurrency"] = SourceCurrencies.Read(unit) ?? "UZS";
            }
        }
        bool explicitlyNotFree = native is { } known && known.TryGetProperty("price", out JsonElement nativePrice)
            && nativePrice.ValueKind == JsonValueKind.Object && nativePrice.TryGetProperty("free", out JsonElement free)
            && free.ValueKind == JsonValueKind.False;
        if (fields.TryGetValue("price", out object? amount)
            && decimal.TryParse(amount?.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal numeric)
            && numeric == 0 && (explicitlyNotFree || Negotiation().IsMatch(priceText ?? string.Empty)))
            fields.Remove("price");
        if (seller is not null) fields["seller"] = new { name = seller };
        if (fields.Count > 0) product["offers"] = fields;
        if (native is { } ad && ad.TryGetProperty("location", out JsonElement location) && location.ValueKind == JsonValueKind.Object)
            product["location"] = new
            {
                name = OlxEmbeddedData.Text(location, "pathName"),
                address = new { addressLocality = OlxEmbeddedData.Text(location, "cityName"), addressRegion = OlxEmbeddedData.Text(location, "regionName") },
            };

        return JsonSerializer.SerializeToElement(product);
    }

    private static bool HasNativeIdentity(JsonElement? native, string key)
    {
        return Uri.TryCreate(OlxEmbeddedData.Text(native, "url"), UriKind.Absolute, out Uri? url) && OlxUrls.AdKey(url) == key;
    }

    private static string? CategoryPath(
        IDocument html,
        Uri basis,
        JsonElement? native)
    {
        var candidates = new List<string>();
        if (native is { } ad && ad.TryGetProperty("category", out JsonElement category))
        {
            if (OlxEmbeddedData.Text(category, "url") is { } url) candidates.Add(url);
            if (OlxEmbeddedData.Text(category, "path") is { } path) candidates.Add(path);
        }
        candidates.AddRange(html.QuerySelectorAll("[data-testid='breadcrumbs'] a[href], [itemtype$='/BreadcrumbList'] a[href]")
            .Select(anchor => anchor.GetAttribute("href")).OfType<string>());

        // The deepest tree category wins, so a city or district never outranks its child; ties go to the longer path.
        return candidates.Select(candidate => OlxUrls.RealEstateCategoryPath(basis, candidate)).OfType<string>()
            .OrderByDescending(DepthOf)
            .ThenByDescending(path => path.Count(character => character == '/'))
            .FirstOrDefault();
    }

    /// <summary>Finds the deepest category of OLX's tree that the capture's published category path names.</summary>
    internal static OlxExternalCategoryType? CategoryOf(Capture capture)
    {
        return PublishedCategoryPath(capture) is { } path ? CategoryOf(path) : null;
    }

    /// <summary>Finds the deepest category of OLX's tree that a category path names.</summary>
    private static OlxExternalCategoryType? CategoryOf(string path)
    {
        string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments is ["oz" or "ru", ..]) segments = segments[1..];
        if (segments.Length == 0) return null;

        // The canonical route, then each parent: OLX often appends the city or region as one more segment.
        return EnumRoutes<OlxExternalCategoryType>.TryFindDeepest("/" + string.Join('/', segments) + "/", out var category) ? category : null;
    }

    /// <summary>Counts the route segments of the deepest category a path names; 0 for a path that names none.</summary>
    private static int DepthOf(string path)
    {
        return CategoryOf(path) is { } category
            ? EnumRoutes<OlxExternalCategoryType>.Routes[category].Split('/', StringSplitOptions.RemoveEmptyEntries).Length
            : 0;
    }

    /// <summary>Reads <c>sourceFields.fields.categoryPath</c> from the capture's structured nodes.</summary>
    private static string? PublishedCategoryPath(Capture capture)
    {
        foreach (JsonElement node in capture.Structured)
        {
            if (node.ValueKind == JsonValueKind.Object && node.TryGetProperty("sourceFields", out JsonElement source)
                && source.ValueKind == JsonValueKind.Object && source.TryGetProperty("fields", out JsonElement fields)
                && OlxEmbeddedData.Text(fields, "categoryPath") is { } path)
                return path;
        }

        return null;
    }

    private static Dictionary<string, object> StableFacts(JsonElement? native)
    {
        var facts = new Dictionary<string, object>(StringComparer.Ordinal);
        if (native is { } ad)
            foreach (string name in StableNativeFields)
                if (ad.TryGetProperty(name, out JsonElement value))
                    facts[name] = StableValue(value);

        return facts;
    }

    private static object StableValue(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var properties = new SortedDictionary<string, object>(StringComparer.Ordinal);
            foreach (JsonProperty property in value.EnumerateObject())
                if (!VolatileProjectionFields.Contains(property.Name))
                    properties[property.Name] = StableValue(property.Value);

            return properties;
        }

        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray().Select(StableValue).ToArray() : value;
    }

    private static bool IsInactive(JsonElement? native)
    {
        return native is { } node && (node.TryGetProperty("isActive", out JsonElement active) && active.ValueKind == JsonValueKind.False
            || OlxEmbeddedData.Text(node, "status") is "inactive" or "removed" or "deleted" or "expired");
    }

    private static bool IsRemoved(IDocument html)
    {
        return html.QuerySelector("[data-testid='ad-inactive'], [data-testid='ad-unavailable'], [data-testid='ad-not-found'], [data-cy='ad-inactive']") is not null
            || html.QuerySelectorAll("h1, h2, [data-testid='ad-status']").Any(node => MissingText().IsMatch(Clean(node.TextContent)));
    }

    private static bool IsChallenge(IDocument html)
    {
        return ChallengeMarker(html) is not null;
    }

    private static string? ChallengeMarker(IDocument html)
    {
        string title = html.Title ?? string.Empty;

        if (ChallengeTitle().IsMatch(title) || ChallengeWords().IsMatch(title) && !IsShowingAds(html)) return "challenge_title";

        return html.QuerySelector("#challenge-form, #cf-challenge-running, form[action*='captcha']") is not null ? "challenge_element" : null;
    }

    /// <summary>Tells whether a page shows an ad, a catalog or a removed ad, whose own words its title repeats.</summary>
    private static bool IsShowingAds(IDocument html)
    {
        return html.QuerySelector("[data-testid='offer_title'], [data-testid='ad_description'], [data-testid='listing-grid']") is not null
            || IsRemoved(html) || OlxEmbeddedData.Ad(html) is not null;
    }

    private static Dictionary<string, string> Attributes(IDocument html)
    {
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (IElement node in html.QuerySelectorAll("[data-testid='ad-parameters-container'] p, [itemprop='additionalProperty']"))
        {
            string text = Clean(node.TextContent);

            if (text.Length == 0) continue;

            string[] parts = text.Split(':', 2, StringSplitOptions.TrimEntries);
            fields[parts[0]] = parts.Length == 2 ? parts[1] : text;
        }

        return fields;
    }

    private static CaptureMedia[] Images(
        IDocument html,
        JsonElement? original,
        JsonElement? native,
        Uri basis)
    {
        var candidates = PhotoUrls(native, "photos").Concat(PhotoUrls(original, "image"))
            .Concat(html.QuerySelectorAll("[data-testid='swiper-image'], .swiper img, meta[property='og:image']")
                .Select(node => node.GetAttribute("content") ?? node.GetAttribute("data-src") ?? node.GetAttribute("src")));
        var urls = new Dictionary<string, Uri>(StringComparer.Ordinal);
        foreach (string? raw in candidates)
        {
            if (!Uri.TryCreate(basis, raw, out Uri? uri) || uri.Scheme != "https" || !uri.IsDefaultPort || uri.UserInfo.Length > 0
                || !(uri.IdnHost == "olxcdn.com" || uri.IdnHost.EndsWith(".olxcdn.com", StringComparison.OrdinalIgnoreCase))) continue;

            string key = uri.GetLeftPart(UriPartial.Path).Split(";s=", 2, StringSplitOptions.None)[0];
            if (!urls.TryGetValue(key, out Uri? current) || current.AbsoluteUri.Contains(";s=", StringComparison.Ordinal) && !uri.AbsoluteUri.Contains(";s=", StringComparison.Ordinal)) urls[key] = uri;
        }

        return urls.Values.Select((uri, index) => new CaptureMedia { Url = uri.AbsoluteUri, Type = MediaType.Image, Position = index }).ToArray();
    }

    private static IEnumerable<string?> PhotoUrls(JsonElement? owner, string field)
    {
        if (owner is not { ValueKind: JsonValueKind.Object } node || !node.TryGetProperty(field, out var photos))
            return [];

        return (photos.ValueKind == JsonValueKind.Array ? photos.EnumerateArray().ToArray() : [photos])
            .Select(photo => photo.ValueKind == JsonValueKind.String ? photo.GetString() : OlxEmbeddedData.Text(photo, "url"));
    }

    private static bool HasMissingGalleryPhotos(
        JsonElement? native,
        JsonElement? original,
        CaptureMedia[] media,
        Uri basis)
    {
        var savedPaths = media.Select(photo => GalleryPath(new Uri(photo.Url))).ToHashSet(StringComparer.Ordinal);
        string[] expected = PhotoUrls(native, "photos").OfType<string>().Where(url => !string.IsNullOrWhiteSpace(url)).ToArray();
        if (expected.Length == 0)
            expected = PhotoUrls(original, "image").OfType<string>().Where(url => !string.IsNullOrWhiteSpace(url)).ToArray();

        return expected.Any(url => !Uri.TryCreate(basis, url, out var photo) || !savedPaths.Contains(GalleryPath(photo)));
    }

    private static string GalleryPath(Uri photo)
    {
        return photo.AbsolutePath.Split(";s=", 2, StringSplitOptions.None)[0];
    }

    private static string? First(IDocument html, string selectors)
    {
        foreach (string selector in selectors.Split(','))
        {
            IElement? element = html.QuerySelector(selector.Trim());
            string value = Clean(element?.GetAttribute("datetime") ?? element?.TextContent);

            if (value.Length > 0) return value;
        }

        return null;
    }

    private static string Lines(INode node)
    {
        return string.Join('\n', string.Join(' ', Parts(node)).Split('\n').Select(Clean).Where(line => line.Length > 0));
    }

    private static IEnumerable<string> Parts(INode node)
    {
        if (node is IText text) yield return text.Data;
        else if (node is not IElement element || element.LocalName is not ("script" or "style" or "nav" or "aside" or "footer"))
        {
            bool block = node is IElement blockNode && blockNode.LocalName is "p" or "li" or "br" or "div";
            if (block) yield return "\n";
            foreach (INode child in node.ChildNodes)
                foreach (string part in Parts(child)) yield return part;
            if (block) yield return "\n";
        }
    }

    private static DateTimeOffset? Timestamp(string? text)
    {
        return text is not null && OffsetTimestamp().IsMatch(text)
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset value) ? value.ToUniversalTime() : null;
    }

    private static bool IsHtml(FetchedDocument document)
    {
        return document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true;
    }

    private static string Decode(FetchedDocument document)
    {
        Encoding encoding = Encoding.UTF8;
        if (document.Charset is { Length: > 0 } charset)
            try { encoding = Encoding.GetEncoding(charset.Trim('\'', '"')); } catch (ArgumentException) { }

        return encoding.GetString(document.Body.Span).TrimStart('\uFEFF');
    }

    private static string Clean(string? text)
    {
        return Space().Replace(text ?? string.Empty, " ").Trim().Normalize(NormalizationForm.FormC);
    }

    private static string? Web(Uri basis, string? raw)
    {
        return Uri.TryCreate(basis, raw, out Uri? uri) && uri.Scheme is "http" or "https" && uri.UserInfo.Length == 0 ? uri.AbsoluteUri : null;
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.SerializationFailed));
    }

    private static Result<CaptureReadResult> Refused(AppError error)
    {
        return Result<CaptureReadResult>.Fail(error);
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Space();
    [GeneratedRegex(@"^(?:объявление (?:неактивно|больше недоступно|больше не доступно)|это объявление больше недоступно|this ad is (?:inactive|no longer available)|e['’ʻ]lon (?:faol emas|mavjud emas))\.?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MissingText();
    [GeneratedRegex(@"access denied|just a moment|captcha|attention required", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChallengeWords();
    [GeneratedRegex(@"^\s*(?:access denied|just a moment|captcha|attention required)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChallengeTitle();
    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}T.*(?:Z|[+-]\d{2}:\d{2})$", RegexOptions.CultureInvariant)]
    private static partial Regex OffsetTimestamp();
    [GeneratedRegex(@"^\s*(?<amount>\d+(?:[ \u00a0]\d{3})*(?:[.,]\d{1,2})?)\s*(?:(?<currency>USD|UZS|EUR|\$|€|so['‘’ʻ`]?m|сўм|сум|[уy]\.?\s?[еe]\.?|uye|ue)(?![\p{L}\p{N}])|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex VisiblePrice();
    [GeneratedRegex(@"договорн|келиш|kelish|negotiab|обмен|ayirboshlash", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Negotiation();
}
