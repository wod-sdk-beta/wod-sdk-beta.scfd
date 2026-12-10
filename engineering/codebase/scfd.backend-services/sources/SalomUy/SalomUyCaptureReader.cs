using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Reads SalomUy's public Tashkent resale apartment pages and their published listing data.</summary>
public sealed partial class SalomUyCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string City = "Ташкент";
    private const string PhotoHost = "img.uysalom.uz";
    private const string GalleryItem = "div[class*='styles_item__']";
    private const string PageParameter = "?page=";
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <inheritdoc />
    public string Key => SalomUySourceAdapter.PostSourceKey;

    /// <inheritdoc />
    public bool IsAllowed(Uri destination) => CatalogPage(destination) is not null || ListingId(destination) is not null;

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document) =>
        document.StatusCode == 200 && document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true
        && IsAllowed(document.FinalUrl);

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(
        FetchedDocument document, CancellationToken cancellationToken = default)
    {
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Invalid("Use a public SalomUy Tashkent resale catalog or apartment page.");

        IDocument html = await new HtmlParser().ParseDocumentAsync(Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running") is not null)
            return Invalid("SalomUy returned an access challenge.");
        if (!Uri.TryCreate(document.FinalUrl, html.QuerySelector("link[rel='canonical']")?.GetAttribute("href"), out var canonical))
            return Invalid("SalomUy did not declare a canonical page.");

        var structured = ReadStructured(html);
        if (CatalogPage(document.RequestUrl) is { } page && page == CatalogPage(document.FinalUrl) && page == CatalogPage(canonical))
            return Discover(html, canonical, page, structured);
        if (ListingId(document.RequestUrl) is { } id && id == ListingId(document.FinalUrl) && id == ListingId(canonical))
            return ReadListing(document, html, canonical, id, structured);

        return Invalid("SalomUy returned a different listing or catalog page.");
    }

    private static Result<CaptureReadResult> Discover(IDocument html, Uri catalog, int page, IReadOnlyList<JsonElement> structured)
    {
        var list = structured.FirstOrDefault(node => String(node, "@type") == "ItemList");
        var items = Property(list, "itemListElement");

        if (items.ValueKind != JsonValueKind.Array)
            return Invalid("SalomUy did not return a listing catalog.");

        var discoveries = new List<DiscoveredUrl>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in items.EnumerateArray())
        {
            var item = Property(entry, "item");
            if (String(item, "@type") != "Product" || !Uri.TryCreate(catalog, String(item, "url"), out var url)
                || ListingId(url) is not { } id || !seen.Add(id))
                continue;

            discoveries.Add(new() { Url = url.AbsoluteUri, ExternalKey = id, Title = Display(String(item, "name"), 500) });
        }

        if (discoveries.Count == 0 && (items.GetArrayLength() != 0 || Number(list, "numberOfItems") != 0))
            return Invalid("SalomUy did not expose any recognizable apartment links.");

        var next = html.QuerySelectorAll("a[href]")
            .Select(link => Uri.TryCreate(catalog, link.GetAttribute("href"), out var destination) ? destination : null)
            .FirstOrDefault(destination => destination is not null && CatalogPage(destination) == (long)page + 1);

        if (next is not null && discoveries.Count > 0)
            discoveries.Add(new() { Url = next.AbsoluteUri, IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discoveries });
    }

    private Result<CaptureReadResult> ReadListing(
        FetchedDocument document, IDocument html, Uri canonical, string id, IReadOnlyList<JsonElement> structured)
    {
        var product = structured.FirstOrDefault(node => String(node, "@type") == "Product"
            && Uri.TryCreate(canonical, String(node, "url"), out var url) && ListingId(url) == id);
        var title = Display(html.QuerySelector("h1")?.TextContent, 500) ?? Display(String(product, "name"), 500);
        var location = Section(html, "Расположение");
        var address = Display(location?.QuerySelector("p")?.TextContent, 1000);
        var place = address?.Split(',', 3, StringSplitOptions.TrimEntries);

        if (product.ValueKind != JsonValueKind.Object || title is null || address is null || place is not { Length: > 0 } || place[0] != City)
            return Invalid("SalomUy did not identify a Tashkent resale apartment.");

        var facts = Section(html, "О квартире");
        var rooms = RoomCount().Match(title);
        var area = Area().Match(Fact(facts, "Общая площадь") ?? title);
        var floor = Floors().Match(Fact(facts, "Этаж") ?? title);
        var offers = Property(product, "offers");
        var photos = Photos(html, Property(product, "image"));
        var district = place.Length > 1 && place[1].EndsWith(" район", StringComparison.OrdinalIgnoreCase) ? place[1] : null;

        var fields = new SalomUyListingFields(id, canonical.AbsoluteUri, title, Display(String(product, "description"), 24000),
            Number(offers, "price") is > 0 and var price ? price : null, Currency(String(offers, "priceCurrency")),
            Integer(rooms.Groups["rooms"].Value), PositiveArea(area.Groups["area"].Value),
            Integer(floor.Groups["floor"].Value), Integer(floor.Groups["floors"].Value),
            City, district, address, PublishedOn(html), photos);
        var sourceFields = fields.ToEnvelope();
        var listing = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product", ["name"] = fields.Title, ["description"] = fields.Description,
            ["offers"] = new { price = fields.PriceAmount, priceCurrency = fields.Currency },
            ["location"] = new { address = new { addressLocality = fields.City, streetAddress = fields.AddressText } },
        });

        return Result<CaptureReadResult>.Ok(new()
        {
            Captures =
            [
                new()
                {
                    ExternalKey = id, Url = fields.Url, RequestUrl = document.RequestUrl.AbsoluteUri,
                    FinalUrl = document.FinalUrl.AbsoluteUri, OriginKey = $"{SalomUySourceAdapter.Host}:ad:{id}",
                    HttpStatus = document.StatusCode, ContentType = document.ContentType,
                    Body = document.Body, CapturedAtUtc = document.FetchedAtUtc, Locale = "ru",
                    ContentProjection = sourceFields.GetRawText(),
                    Structured = [listing, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
                    Media = photos.Select((url, index) => new CaptureMedia { Url = url, Type = MediaType.Image, Position = index }).ToArray(),
                },
            ],
        });
    }

    private static List<JsonElement> ReadStructured(IDocument html)
    {
        var nodes = new List<JsonElement>();
        foreach (var script in html.QuerySelectorAll("script[type='application/ld+json']"))
        {
            try
            {
                var node = JsonSerializer.Deserialize<JsonElement>(script.TextContent);
                if (node.ValueKind == JsonValueKind.Object) nodes.Add(node);
            }
            catch (JsonException)
            {
                // Another structured node can still contain the catalog or current listing.
            }
        }

        return nodes;
    }

    private static IElement? Section(IDocument html, string heading) => html.QuerySelectorAll("h2")
        .FirstOrDefault(element => Display(element.TextContent, 100) == heading)?.ParentElement;

    private static string? Fact(IElement? section, string label)
    {
        var marker = section?.QuerySelectorAll("p").FirstOrDefault(element => Display(element.TextContent, 100) == label);

        return Display(marker?.ParentElement?.Children.FirstOrDefault(child => child.LocalName == "span")?.TextContent, 100);
    }

    private static string[] Photos(IDocument html, JsonElement images)
    {
        var originals = images.ValueKind == JsonValueKind.Array
            ? images.EnumerateArray().Where(node => node.ValueKind == JsonValueKind.String).Select(node => Photo(node.GetString()))
                .OfType<Uri>().DistinctBy(PhotoKey).ToDictionary(PhotoKey, StringComparer.Ordinal)
            : new Dictionary<string, Uri>(StringComparer.Ordinal);
        var gallery = html.QuerySelectorAll("picture img[src]")
            .FirstOrDefault(image => Photo(image.GetAttribute("src")) is { } url && originals.ContainsKey(PhotoKey(url))
                && image.Closest(GalleryItem) is not null)?.Closest(GalleryItem)?.ParentElement;
        var slides = gallery?.Children.Where(item => item.Matches(GalleryItem))
            .Select(item => Photo(item.QuerySelector("picture img[src]")?.GetAttribute("src"))).OfType<Uri>() ?? [];

        return slides.Concat(originals.Values).DistinctBy(PhotoKey)
            .Select(url => originals.GetValueOrDefault(PhotoKey(url), url).AbsoluteUri).ToArray();
    }

    private static Uri? Photo(string? url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && IsHost(uri, PhotoHost) && uri.AbsolutePath.Length > 1 ? uri : null;

    private static string PhotoKey(Uri uri) => uri.AbsolutePath[(uri.AbsolutePath.LastIndexOf('/') + 1)..];

    private static DateOnly? PublishedOn(IDocument html)
    {
        var published = html.QuerySelectorAll("span").Select(node => Display(node.TextContent, 50))
            .FirstOrDefault(text => text?.StartsWith("Размещено ", StringComparison.Ordinal) == true);

        return published is not null && DateOnly.TryParseExact(published.AsSpan("Размещено ".Length), "dd.MM.yyyy",
            Invariant, DateTimeStyles.None, out var day) ? day : null;
    }

    private static int? CatalogPage(Uri uri)
    {
        if (!IsHost(uri, SalomUySourceAdapter.Host)
            || uri.AbsolutePath.TrimEnd('/') != SalomUySourceAdapter.CatalogPath) return null;
        if (uri.Query.Length == 0) return 1;

        return uri.Query.StartsWith(PageParameter, StringComparison.Ordinal)
            && int.TryParse(uri.Query.AsSpan(PageParameter.Length), NumberStyles.None, Invariant, out var page) && page > 0 ? page : null;
    }

    private static string? ListingId(Uri uri)
    {
        if (!IsHost(uri, SalomUySourceAdapter.Host) || uri.Query.Length != 0
            || !uri.AbsolutePath.StartsWith(SalomUySourceAdapter.ListingPath, StringComparison.Ordinal)) return null;

        var id = uri.AbsolutePath[SalomUySourceAdapter.ListingPath.Length..].TrimEnd('/');

        return id is { Length: > 0 and <= 24 } && id.All(char.IsAsciiDigit) ? id : null;
    }

    private static bool IsHost(Uri uri, string host) => uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps
        && uri.IsDefaultPort && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0 && uri.IdnHost == host;

    private static string? Display(string? value, int limit)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;

        string text = Whitespace().Replace(value.Replace("\0", string.Empty, StringComparison.Ordinal), " ").Trim();

        return text.Length > limit ? text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)] : text;
    }

    private static JsonElement Property(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) ? value : default;

    private static string? String(JsonElement node, string key) =>
        Property(node, key) is { ValueKind: JsonValueKind.String } field ? field.GetString() : null;

    private static decimal? Number(JsonElement node, string key) => Property(node, key) switch
    {
        { ValueKind: JsonValueKind.Number } field when field.TryGetDecimal(out var amount) => amount,
        { ValueKind: JsonValueKind.String } field when decimal.TryParse(field.GetString(), NumberStyles.Number, Invariant, out var amount) => amount,
        _ => null,
    };

    private static int? Integer(string input) => int.TryParse(input, NumberStyles.AllowLeadingSign, Invariant, out var value) ? value : null;

    private static decimal? PositiveArea(string input) =>
        decimal.TryParse(input.Replace(',', '.'), NumberStyles.AllowDecimalPoint, Invariant, out var area) && area > 0 ? area : null;

    private static string? Currency(string? input) =>
        input is { Length: 3 } && input.All(char.IsAsciiLetter) ? input.ToUpperInvariant() : null;

    private static Result<CaptureReadResult> Invalid(string message) => Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(message));

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^(?<rooms>[1-9][0-9]{0,2})\s*[-–]\s*комн\.", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RoomCount();

    [GeneratedRegex(@"(?<area>[0-9]{1,6}(?:[.,][0-9]{1,3})?)\s*м[²2]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Area();

    [GeneratedRegex(@"(?<floor>-?[0-9]{1,3})\s*(?:/|из)\s*(?<floors>[1-9][0-9]{0,2})(?![0-9])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Floors();
}
