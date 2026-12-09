using System.Globalization;
using System.Text.Json;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uybor;

/// <summary>Reads a page of Uybor's public listing API, filtered to Tashkent apartments for rent or sale, and captures
/// every item on it with the URL a visitor opens on <c>uybor.uz</c>.</summary>
public sealed class UyborCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "uybor-api@1";
    private const string ListingPath = "/listings/";
    private const long Apartments = 7;
    private const long Tashkent = 13;
    private static readonly string[] Operations = ["rent", "sale"];

    // The item properties this version types or deliberately leaves out (viewer state).
    private static readonly HashSet<string> KnownProperties = new(StringComparer.Ordinal)
    {
        "id", "userId", "operationType", "categoryId", "subCategoryId", "description", "price", "priceCurrency",
        "isPriceAuction", "priceType", "address", "countryId", "regionId", "cityId", "districtId", "streetId", "zoneId",
        "room", "metroId", "lat", "lng", "pricePeriodUnit", "square", "floor", "floorTotal", "isNewBuilding", "repair",
        "foundation", "residentialComplexId", "createdAt", "updatedAt", "media", "moderationStatus", "isActive", "upAt",
        "expiredAt", "urgentlyExpiredAt", "verifiedExpiredAt", "premiumExpiredAt", "vipExpiredAt", "views", "clicks",
        "favorites", "isFavorite", "isVip", "isPremium", "isUrgently", "priceEquivalent", "prices",
    };

    /// <inheritdoc />
    public string Key => "uybor-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return CatalogPage(destination) is not null;
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return document.StatusCode == 200 && IsAllowed(document.FinalUrl);
    }

    /// <inheritdoc />
    public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Task.FromResult(Invalid("Use a public Uybor Tashkent apartment catalog page."));

        CatalogRef catalog = CatalogPage(document.FinalUrl)!.Value;
        if (catalog != CatalogPage(document.RequestUrl))
            return Task.FromResult(Invalid("Uybor redirected to another catalog page."));

        try
        {
            using JsonDocument json = JsonDocument.Parse(document.Body);
            return Task.FromResult(Read(document, json.RootElement, catalog));
        }
        catch (JsonException)
        {
            return Task.FromResult(Invalid("Uybor did not return listing JSON."));
        }
    }

    private Result<CaptureReadResult> Read(FetchedDocument document, JsonElement root, CatalogRef catalog)
    {
        JsonElement results = Property(root, "results");
        long? total = Integer(root, "total");

        if (results.ValueKind != JsonValueKind.Array || total is not >= 0)
            return Invalid("Uybor did not return a catalog page.");

        var captures = new List<Capture>();
        var seen = new HashSet<long>();
        int identified = 0;
        foreach (JsonElement item in results.EnumerateArray())
        {
            if (Integer(item, "id") is not { } id || id <= 0)
                continue;

            identified++;
            if (!seen.Add(id) || !IsInScope(item, catalog.Operation))
                continue;

            captures.Add(ReadListing(document, item, id.ToString(CultureInfo.InvariantCulture), catalog.Operation));
        }

        int count = results.GetArrayLength();
        if (count > 0 && identified == 0)
            return Invalid("Uybor returned catalog items without IDs.");

        var discovered = new List<DiscoveredUrl>();
        if (count > 0 && (long)catalog.Page * UyborSourceAdapter.PageSize < total)
            discovered.Add(new() { Url = CatalogUrl(catalog.Operation, catalog.Page + 1), IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Captures = captures, Discovered = discovered, IsComplete = false });
    }

    // The Tashkent gate: the catalog filter is on the request, and each item must still say Tashkent city, apartments and
    // the catalog's own operation.
    private static bool IsInScope(JsonElement item, string operation)
    {
        return Integer(item, "regionId") == Tashkent && Integer(item, "categoryId") == Apartments
            && Scalar(item, "operationType") == operation;
    }

    private Capture ReadListing(FetchedDocument document, JsonElement item, string id, string operation)
    {
        string url = "https://" + UyborSourceAdapter.PublicHost + ListingPath + id;
        UyborMedia[] media = Media(Property(item, "media"));
        string[] images = [.. media.Select(photo => photo.Url)];
        var fields = new UyborSourceFields
        {
            ExternalId = id,
            Url = url,
            OperationType = operation,
            CategoryId = Integer(item, "categoryId"),
            SubCategoryId = Integer(item, "subCategoryId"),
            Description = Text(item, "description", UyborSourceFields.DescriptionLimit),
            Price = Number(item, "price"),
            PriceCurrency = Text(item, "priceCurrency", UyborSourceFields.LabelLimit),
            PriceType = Text(item, "priceType", UyborSourceFields.LabelLimit),
            IsPriceAuction = Boolean(item, "isPriceAuction"),
            PricePeriodUnit = Text(item, "pricePeriodUnit", UyborSourceFields.LabelLimit),
            PriceEquivalent = Number(item, "priceEquivalent"),
            Prices = Prices(Property(item, "prices")),
            Address = Text(item, "address", UyborSourceFields.LabelLimit),
            CountryId = Integer(item, "countryId"),
            RegionId = Integer(item, "regionId"),
            CityId = Integer(item, "cityId"),
            DistrictId = Integer(item, "districtId"),
            StreetId = Integer(item, "streetId"),
            ZoneId = Integer(item, "zoneId"),
            MetroId = Integer(item, "metroId"),
            ResidentialComplexId = Integer(item, "residentialComplexId"),
            Room = Text(item, "room", UyborSourceFields.LabelLimit),
            Lat = Number(item, "lat"),
            Lng = Number(item, "lng"),
            Square = Number(item, "square"),
            Floor = WholeNumber(item, "floor"),
            FloorTotal = WholeNumber(item, "floorTotal"),
            IsNewBuilding = Boolean(item, "isNewBuilding"),
            Repair = Text(item, "repair", UyborSourceFields.LabelLimit),
            Foundation = Text(item, "foundation", UyborSourceFields.LabelLimit),
            UserId = Integer(item, "userId"),
            ModerationStatus = Text(item, "moderationStatus", UyborSourceFields.LabelLimit),
            IsActive = Boolean(item, "isActive"),
            IsVip = Boolean(item, "isVip"),
            IsPremium = Boolean(item, "isPremium"),
            IsUrgently = Boolean(item, "isUrgently"),
            CreatedAt = Instant(item, "createdAt"),
            UpdatedAt = Instant(item, "updatedAt"),
            UpAt = Instant(item, "upAt"),
            ExpiredAt = Instant(item, "expiredAt"),
            UrgentlyExpiredAt = Instant(item, "urgentlyExpiredAt"),
            VerifiedExpiredAt = Instant(item, "verifiedExpiredAt"),
            PremiumExpiredAt = Instant(item, "premiumExpiredAt"),
            VipExpiredAt = Instant(item, "vipExpiredAt"),
            Views = WholeNumber(item, "views"),
            Clicks = WholeNumber(item, "clicks"),
            Favorites = WholeNumber(item, "favorites"),
            Media = media,
            ImageUrls = images,
            Attributes = Attributes(item),
        };
        string? currency = fields.PriceCurrency?.ToUpperInvariant();
        JsonElement sourceFields = fields.ToEnvelope(ParserVersion);
        JsonElement product = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product",
            ["name"] = Headline(fields.Description),
            ["description"] = fields.Description,
            ["url"] = url,
            ["image"] = images,
            ["offers"] = new Dictionary<string, object?>
            {
                ["@type"] = "Offer",
                ["price"] = fields.Price,
                ["priceCurrency"] = currency,
                ["businessFunction"] = operation == "rent"
                    ? "http://purl.org/goodrelations/v1#LeaseOut" : "http://purl.org/goodrelations/v1#Sell",
            },
            ["location"] = new Dictionary<string, object?>
            {
                ["address"] = new Dictionary<string, object?>
                {
                    ["@type"] = "PostalAddress",
                    ["streetAddress"] = fields.Address,
                    ["addressLocality"] = "Tashkent",
                    ["addressCountry"] = "UZ",
                },
                ["geo"] = fields.Lat is null || fields.Lng is null ? null
                    : new Dictionary<string, object?>
                    {
                        ["@type"] = "GeoCoordinates", ["latitude"] = fields.Lat, ["longitude"] = fields.Lng,
                    },
            },
        });
        return new Capture
        {
            ExternalKey = id,
            Url = url,
            OriginKey = $"{UyborSourceAdapter.PublicHost}:ad:{id}",
            RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode,
            CapturedAtUtc = document.FetchedAtUtc,
            ContentType = document.ContentType,
            Body = document.Body,
            PublishedAtUtc = fields.CreatedAt,
            // The counters are metrics, so they stay out of the projection whose hash marks a changed post.
            ContentProjection = (fields with { Views = null, Clicks = null, Favorites = null }).ToEnvelope(ParserVersion).GetRawText(),
            Structured = [product, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
            Media = images.Select((image, index) => new CaptureMedia
            {
                Url = image, Type = MediaType.Image, Position = index,
            }).ToArray(),
        };
    }

    // The API publishes no title; the post's own first line names it, as the seller wrote it.
    private static string? Headline(string? description)
    {
        string? line = description?.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        return UyborSourceFields.ReadText(line, 200);
    }

    private static UyborPrices? Prices(JsonElement prices)
    {
        if (prices.ValueKind != JsonValueKind.Object)
            return null;

        var converted = new UyborPrices { Usd = Number(prices, "usd"), Uzs = Number(prices, "uzs") };
        return converted == new UyborPrices() ? null : converted;
    }

    private static UyborMedia[] Media(JsonElement items)
    {
        if (items.ValueKind != JsonValueKind.Array)
            return [];

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var media = new List<UyborMedia>();
        foreach (JsonElement item in items.EnumerateArray())
        {
            if (!Uri.TryCreate(Scalar(item, "url"), UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps
                || !url.IsDefaultPort || url.UserInfo.Length != 0 || url.AbsoluteUri.Length > UyborSourceFields.UrlLimit
                || !(url.IdnHost == UyborSourceAdapter.PublicHost
                    || url.IdnHost.EndsWith("." + UyborSourceAdapter.PublicHost, StringComparison.Ordinal))
                || !seen.Add(url.AbsoluteUri))
                continue;

            media.Add(new()
            {
                Id = Integer(item, "id"),
                FileName = Text(item, "fileName", UyborSourceFields.LabelLimit),
                Url = url.AbsoluteUri,
            });
            if (media.Count == UyborSourceFields.ImageLimit)
                break;
        }

        return [.. media];
    }

    private static SortedDictionary<string, string> Attributes(JsonElement item)
    {
        var attributes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty property in item.EnumerateObject())
        {
            if (KnownProperties.Contains(property.Name) || attributes.Count >= UyborSourceFields.AttributeLimit)
                continue;

            string key = $"property.{property.Name}";
            string? value = property.Value.ValueKind switch
            {
                JsonValueKind.Object or JsonValueKind.Array => property.Value.GetRawText(),
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                _ => Scalar(item, property.Name),
            };
            if (UyborSourceFields.ReadText(value, UyborSourceFields.AttributeValueLimit) is { } text
                && key.Length <= UyborSourceFields.AttributeNameLimit && !key.Contains('\0'))
                attributes.TryAdd(key, text);
        }

        return attributes;
    }

    private static string CatalogUrl(string operation, int page)
    {
        return string.Create(CultureInfo.InvariantCulture,
            $"https://{UyborSourceAdapter.Host}{UyborSourceAdapter.Path}?operationType__eq={operation}&category__eq={Apartments}&region__eq={Tashkent}&limit={UyborSourceAdapter.PageSize}&page={page}");
    }

    private static CatalogRef? CatalogPage(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length != 0
            || url.Fragment.Length != 0 || url.IdnHost != UyborSourceAdapter.Host || url.AbsolutePath != UyborSourceAdapter.Path)
            return null;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string pair in url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] parts = pair.Split('=', 2);
            if (parts.Length != 2 || !values.TryAdd(parts[0], parts[1]))
                return null;
        }

        string expectedLimit = UyborSourceAdapter.PageSize.ToString(CultureInfo.InvariantCulture);
        if (values.Count != 5 || !values.TryGetValue("operationType__eq", out var operation) || !Operations.Contains(operation)
            || values.GetValueOrDefault("category__eq") != "7" || values.GetValueOrDefault("region__eq") != "13"
            || values.GetValueOrDefault("limit") != expectedLimit
            || !int.TryParse(values.GetValueOrDefault("page"), NumberStyles.None, CultureInfo.InvariantCulture, out int page) || page < 1)
            return null;

        return new(operation, page);
    }

    private static JsonElement Property(JsonElement node, string key)
    {
        return node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) ? value : default;
    }

    private static string? Scalar(JsonElement node, string key)
    {
        JsonElement value = Property(node, key);
        return value.ValueKind switch
        {
            JsonValueKind.String when value.GetString()?.Trim() is { Length: > 0 } text => text,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    private static string? Text(JsonElement node, string key, int limit)
    {
        JsonElement value = Property(node, key);
        return value.ValueKind == JsonValueKind.String ? UyborSourceFields.ReadText(value.GetString(), limit) : null;
    }

    private static decimal? Number(JsonElement node, string key)
    {
        return decimal.TryParse(Scalar(node, key), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)
            ? number : null;
    }

    private static long? Integer(JsonElement node, string key)
    {
        return long.TryParse(Scalar(node, key), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number)
            ? number : null;
    }

    private static int? WholeNumber(JsonElement node, string key)
    {
        return int.TryParse(Scalar(node, key), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
            ? number : null;
    }

    private static bool? Boolean(JsonElement node, string key)
    {
        return Property(node, key).ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null,
        };
    }

    private static DateTimeOffset? Instant(JsonElement node, string key)
    {
        return Property(node, key).ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(Scalar(node, key),
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instant)
            ? instant.ToUniversalTime() : null;
    }

    private static Result<CaptureReadResult> Invalid(string message)
    {
        return Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(message));
    }

    private readonly record struct CatalogRef(string Operation, int Page);
}
