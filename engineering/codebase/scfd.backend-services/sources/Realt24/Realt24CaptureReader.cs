using System.Globalization;
using System.Text;
using System.Text.Json;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realt24;

/// <summary>Reads Realt24's Tashkent apartment catalogs and the structured fields of each ad from the page's
/// <c>__NEXT_DATA__</c>, without running any page script.</summary>
public sealed class Realt24CaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "realt24-next@1";
    private const string ListingPath = "/listing/";
    private const string CityRouteKey = "tashkentcity";
    private const string AreaAttribute = "1";
    private const string RoomsAttribute = "8";
    private const string FloorAttribute = "17";
    private const string BuildingFloorsAttribute = "19";
    private const string CeilingAttribute = "20";
    private static readonly string[] ApartmentSubCategories = ["flatrent", "secondaryflatsale", "newbuildingflatsale"];
    private static readonly string[] TashkentNames = ["Toshkent", "Tashkent", "Ташкент", "Тошкент"];

    // The ad properties this version types or deliberately leaves out (contact number, viewer state).
    private static readonly HashSet<string> KnownProperties = new(StringComparer.Ordinal)
    {
        "id", "type", "name", "secondaryName", "statusKey", "price", "priceByUnit", "unit", "currency", "description",
        "phone", "videoLink", "viewCount", "isCommissioned", "imageSets", "layoutImageSets", "isFavorite", "isHidden",
        "createdAt", "updatedAt", "publishedAt", "tariffKey", "categoryType", "category", "subCategory", "address",
        "propertyUser",
    };

    /// <inheritdoc />
    public string Key => "realt24-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return CatalogPage(destination) is not null || ListingId(destination) is not null;
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return document.StatusCode == 200
            && document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true
            && IsAllowed(document.FinalUrl);
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(
        FetchedDocument document,
        CancellationToken cancellationToken = default)
    {
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Invalid("Use a public Realt24 Tashkent apartment catalog or ad page.");

        string? id = ListingId(document.FinalUrl);
        CatalogRef? catalog = CatalogPage(document.FinalUrl);

        if (id != ListingId(document.RequestUrl) || catalog != CatalogPage(document.RequestUrl))
            return Invalid("Realt24 redirected to another ad or catalog page.");

        IDocument html = await new HtmlParser().ParseDocumentAsync(
            Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running") is not null)
            return Invalid("Realt24 returned an access challenge.");

        JsonElement next = Parse(html.QuerySelector("script#__NEXT_DATA__")?.TextContent);
        if (next.ValueKind != JsonValueKind.Object)
            return Invalid("The Realt24 page carries no readable __NEXT_DATA__.");

        return id is null ? Discover(catalog!.Value, next) : ReadListing(document, html, next, id);
    }

    private static Result<CaptureReadResult> Discover(CatalogRef catalog, JsonElement next)
    {
        JsonElement pageProps = Property(Property(next, "props"), "pageProps");
        JsonElement seoPage = Property(pageProps, "seoPage");
        string transaction = TransactionKey(catalog.TransactionType);

        if (Scalar(Property(seoPage, "searchRequest"), "categoryType") != transaction
            || Scalar(Property(seoPage, "address"), "routeKey") != CityRouteKey)
            return Invalid("The page is not the requested Realt24 Tashkent apartment catalog.");

        string page = catalog.Page.ToString(CultureInfo.InvariantCulture);
        JsonElement results = Queries(pageProps)
            .Where(query => QueryName(query) == "/properties")
            .Where(query => QueryArguments(query) is var arguments
                && arguments.GetValueOrDefault("categoryType") == transaction
                && arguments.GetValueOrDefault("addressRouteKey") == CityRouteKey
                && arguments.GetValueOrDefault("page") == page)
            .Select(query => Property(Property(query, "state"), "data"))
            .FirstOrDefault();
        JsonElement meta = Property(results, "meta");

        if (Scalar(meta, "currentPage") != page)
            return Invalid("The Realt24 catalog did not return the requested page.");

        var discovered = new List<DiscoveredUrl>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in Items(Property(results, "data")))
        {
            if (NumericId(Scalar(item, "id")) is not { } id || !seen.Add(id)
                || Scalar(Property(item, "categoryType"), "key") is { } key && key != transaction)
                continue;

            discovered.Add(new() { Url = ListingUrl(id), ExternalKey = id });
        }

        if (discovered.Count == 0)
            return Invalid("The Realt24 catalog page lists no ads.");

        if (Property(meta, "hasNext").ValueKind == JsonValueKind.True)
            discovered.Add(new() { Url = CatalogUrl(catalog.TransactionType, catalog.Page + 1), IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discovered });
    }

    private Result<CaptureReadResult> ReadListing(FetchedDocument document, IDocument html, JsonElement next, string id)
    {
        JsonElement[] queries = Queries(Property(Property(next, "props"), "pageProps")).ToArray();
        JsonElement ad = QueryData(queries, $"/properties/{id}");
        JsonElement address = Property(ad, "address");
        string? addressText = Text(address, "fullAddress", Realt24SourceFields.LabelLimit);
        string[] parts = addressText?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        string? city = parts.FirstOrDefault();
        string? root = BreadcrumbRoot(QueryData(queries, "/seo-pages/breadcrumbs"));
        bool inTashkent = root is not null ? root is "toshkent" or "tashkent" : city is not null && TashkentNames.Contains(city);
        Realt24TransactionType? transaction = Scalar(Property(ad, "categoryType"), "key") switch
        {
            "rent" => Realt24TransactionType.Rent,
            "sale" => Realt24TransactionType.Sale,
            _ => null,
        };
        string? subCategory = Scalar(Property(ad, "subCategory"), "key");
        string? title = Text(ad, "name", Realt24SourceFields.TitleLimit) ?? Text(ad, "secondaryName", Realt24SourceFields.TitleLimit);

        if (Scalar(ad, "id") != id || Scalar(Property(next, "query"), "id") is { } routeId && routeId != id || title is null)
            return Invalid("The page did not identify the requested Realt24 ad.");
        if (transaction is null || subCategory is null || !ApartmentSubCategories.Contains(subCategory) || !inTashkent)
            return Invalid("The Realt24 ad is not a Tashkent apartment for rent or sale.");

        Realt24CurrencyType? currency = Scalar(ad, "currency")?.ToLowerInvariant() switch
        {
            "usd" => Realt24CurrencyType.Usd,
            "uzs" => Realt24CurrencyType.Uzs,
            "eur" => Realt24CurrencyType.Eur,
            "rub" => Realt24CurrencyType.Rub,
            _ => null,
        };
        Realt24Prices? prices = Prices(Property(ad, "price"));
        Realt24Prices? pricesPerUnit = Prices(Property(ad, "priceByUnit"));
        decimal? amount = currency switch
        {
            Realt24CurrencyType.Usd => prices?.Usd,
            Realt24CurrencyType.Uzs => prices?.Uzs,
            Realt24CurrencyType.Eur => prices?.Eur,
            Realt24CurrencyType.Rub => prices?.Rub,
            _ => null,
        };
        Dictionary<string, (string Label, string Value)> characteristics = Characteristics(QueryData(queries, $"/properties/{id}/attributes"));
        JsonElement geo = Property(address, "geoLocation");
        JsonElement seller = Property(ad, "propertyUser");
        JsonElement role = Property(seller, "role");
        string? sellerName = Realt24SourceFields.ReadText(
            string.Join(" ", new[] { Scalar(seller, "firstName"), Scalar(seller, "lastName") }.OfType<string>()),
            Realt24SourceFields.LabelLimit);
        DateTimeOffset? published = Instant(ad, "publishedAt") ?? Instant(ad, "createdAt");
        string[] images = ImageUrls(Property(ad, "imageSets"));
        string url = ListingUrl(id);

        var fields = new Realt24SourceFields
        {
            ExternalId = id,
            Url = url,
            LocaleType = Scalar(next, "locale") switch { "uz" => Realt24LocaleType.Uz, "ru" => Realt24LocaleType.Ru, _ => null },
            Title = title,
            SecondaryTitle = Text(ad, "secondaryName", Realt24SourceFields.TitleLimit),
            Description = Text(ad, "description", Realt24SourceFields.DescriptionLimit),
            Status = Text(ad, "statusKey", Realt24SourceFields.LabelLimit),
            TransactionType = transaction.Value,
            CategoryKey = Text(Property(ad, "category"), "key", Realt24SourceFields.LabelLimit),
            SubCategoryKey = subCategory,
            SubCategoryName = Text(Property(ad, "subCategory"), "name", Realt24SourceFields.LabelLimit),
            PriceAmount = amount,
            CurrencyType = currency,
            Prices = prices,
            PricesPerUnit = pricesPerUnit,
            PriceUnit = Text(ad, "unit", Realt24SourceFields.LabelLimit) is { } unit && unit != "empty" ? unit : null,
            IsCommissioned = Boolean(ad, "isCommissioned"),
            AreaSquareMetres = PositiveDecimal(Characteristic(characteristics, AreaAttribute)),
            RoomCount = WholeNumber(Characteristic(characteristics, RoomsAttribute)) is >= 0 and var rooms ? rooms : null,
            Floor = WholeNumber(Characteristic(characteristics, FloorAttribute)),
            BuildingFloors = WholeNumber(Characteristic(characteristics, BuildingFloorsAttribute)) is > 0 and var floors ? floors : null,
            CeilingHeightMetres = PositiveDecimal(Characteristic(characteristics, CeilingAttribute)),
            City = city,
            District = parts.Skip(1).FirstOrDefault(part => part.EndsWith(" tumani", StringComparison.OrdinalIgnoreCase)
                || part.EndsWith(" район", StringComparison.OrdinalIgnoreCase)),
            Street = Text(address, "area", Realt24SourceFields.LabelLimit),
            House = Text(address, "house", Realt24SourceFields.LabelLimit),
            AddressText = addressText,
            LocationRouteKey = Text(address, "addressRouteKey", Realt24SourceFields.LabelLimit),
            LocationTypeKey = Text(address, "addressTypeKey", Realt24SourceFields.LabelLimit),
            Latitude = Number(geo, "latitude"),
            Longitude = Number(geo, "longitude"),
            Metros = Metros(Property(address, "metros")),
            SellerId = Text(seller, "id", Realt24SourceFields.IdLimit),
            SellerRole = Text(role, "key", Realt24SourceFields.LabelLimit),
            SellerRoleName = Text(role, "name", Realt24SourceFields.LabelLimit),
            SellerName = sellerName,
            HasPhone = Scalar(ad, "phone") is not null,
            VideoUrl = Text(ad, "videoLink", Realt24SourceFields.UrlLimit),
            ViewCount = WholeNumber(Scalar(ad, "viewCount")),
            TariffKey = Text(ad, "tariffKey", Realt24SourceFields.LabelLimit),
            PostedAtText = Realt24SourceFields.ReadText(html.QuerySelector("time[datetime]")?.TextContent,
                Realt24SourceFields.DateTextLimit),
            PublishedAtUtc = published,
            CreatedAtUtc = Instant(ad, "createdAt"),
            UpdatedAtUtc = Instant(ad, "updatedAt"),
            ImageUrls = images,
            LayoutImageUrls = ImageUrls(Property(ad, "layoutImageSets")),
            Attributes = Attributes(characteristics, ad),
        };
        JsonElement sourceFields = fields.ToEnvelope(ParserVersion);
        JsonElement product = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product",
            ["name"] = fields.Title,
            ["description"] = fields.Description,
            ["url"] = url,
            ["image"] = images,
            ["offers"] = new Dictionary<string, object?>
            {
                ["@type"] = "Offer",
                ["price"] = amount,
                ["priceCurrency"] = currency is null ? null : CurrencyCode(currency.Value),
                ["businessFunction"] = transaction == Realt24TransactionType.Rent
                    ? "http://purl.org/goodrelations/v1#LeaseOut" : "http://purl.org/goodrelations/v1#Sell",
            },
            ["location"] = new Dictionary<string, object?>
            {
                ["address"] = new Dictionary<string, object?>
                {
                    ["@type"] = "PostalAddress",
                    ["streetAddress"] = string.Join(", ", new[] { fields.Street, fields.House }.OfType<string>()) is { Length: > 0 } street
                        ? street : null,
                    ["addressLocality"] = fields.City,
                    ["addressRegion"] = fields.District,
                    ["addressCountry"] = "UZ",
                },
                ["geo"] = fields.Latitude is null || fields.Longitude is null ? null
                    : new Dictionary<string, object?>
                    {
                        ["@type"] = "GeoCoordinates", ["latitude"] = fields.Latitude, ["longitude"] = fields.Longitude,
                    },
            },
        });
        var capture = new Capture
        {
            ExternalKey = id,
            Url = url,
            OriginKey = $"{Realt24SourceAdapter.Host}:ad:{id}",
            RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode,
            CapturedAtUtc = document.FetchedAtUtc,
            ContentType = document.ContentType,
            Body = document.Body,
            PublishedAtUtc = published,
            Locale = fields.LocaleType switch { Realt24LocaleType.Uz => "uz-Latn", Realt24LocaleType.Ru => "ru", _ => null },
            // The view count is a metric, so it stays out of the projection whose hash marks a changed post.
            ContentProjection = (fields with { ViewCount = null }).ToEnvelope(ParserVersion).GetRawText(),
            Structured = [product, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
            Media = images.Select((image, index) => new CaptureMedia
            {
                Url = image, Type = MediaType.Image, Position = index,
            }).ToArray(),
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture] });
    }

    private static Dictionary<string, (string Label, string Value)> Characteristics(JsonElement groups)
    {
        var values = new Dictionary<string, (string Label, string Value)>(StringComparer.Ordinal);
        foreach (JsonElement attribute in Items(groups).SelectMany(group => Items(Property(group, "attributes"))))
        {
            if (Scalar(attribute, "id") is { } attributeId && Scalar(attribute, "name") is { } label
                && Realt24SourceFields.ReadText(Scalar(attribute, "value"), Realt24SourceFields.AttributeValueLimit) is { } value)
                values.TryAdd(attributeId, (label, value));
        }

        return values;
    }

    private static string? Characteristic(Dictionary<string, (string Label, string Value)> characteristics, string id)
    {
        return characteristics.TryGetValue(id, out var characteristic) ? characteristic.Value : null;
    }

    private static SortedDictionary<string, string> Attributes(
        Dictionary<string, (string Label, string Value)> characteristics,
        JsonElement ad)
    {
        var attributes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (label, value) in characteristics.Values)
            Add(attributes, label, value);

        if (ad.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in ad.EnumerateObject().Where(property => !KnownProperties.Contains(property.Name)))
                Add(attributes, $"property.{property.Name}", Scalar(ad, property.Name));
        }

        return attributes;
    }

    private static void Add(SortedDictionary<string, string> attributes, string name, string? value)
    {
        string? key = name.Trim();
        string? text = Realt24SourceFields.ReadText(value, Realt24SourceFields.AttributeValueLimit);
        if (attributes.Count < Realt24SourceFields.AttributeLimit && text is not null
            && key is { Length: > 0 and <= Realt24SourceFields.AttributeNameLimit } && !key.Contains('\0'))
            attributes.TryAdd(key, text);
    }

    private static Realt24Prices? Prices(JsonElement price)
    {
        if (price.ValueKind != JsonValueKind.Object)
            return null;

        var prices = new Realt24Prices
        {
            Uzs = Number(price, "uzs"), Usd = Number(price, "usd"), Eur = Number(price, "eur"), Rub = Number(price, "rub"),
        };
        return prices == new Realt24Prices() ? null : prices;
    }

    private static Realt24Metro[] Metros(JsonElement metros)
    {
        return Items(metros)
            .Select(metro => Text(metro, "key", Realt24SourceFields.LabelLimit) is { } key
                ? new Realt24Metro
                {
                    Key = key,
                    Name = Text(metro, "name", Realt24SourceFields.LabelLimit),
                    LineKey = Text(metro, "routeKey", Realt24SourceFields.LabelLimit),
                    DistanceMetres = WholeNumber(Scalar(metro, "distance")),
                }
                : null)
            .OfType<Realt24Metro>()
            .Take(Realt24SourceFields.MetroLimit)
            .ToArray();
    }

    private static string[] ImageUrls(JsonElement imageSets)
    {
        return Items(imageSets)
            .Select(set => Scalar(set, "original"))
            .Select(image => Uri.TryCreate(image, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
                && url.IsDefaultPort && url.UserInfo.Length == 0 && url.AbsoluteUri.Length <= Realt24SourceFields.UrlLimit
                    ? url.AbsoluteUri : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Take(Realt24SourceFields.ImageLimit)
            .ToArray();
    }

    private static string? BreadcrumbRoot(JsonElement breadcrumbs)
    {
        string? path = Items(breadcrumbs).Select(crumb => Scalar(crumb, "pageUrl")).FirstOrDefault(path => path is not null);
        string[] segments = path?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];
        return segments.Length > 1 && segments[0] == "ru" ? segments[1] : segments.FirstOrDefault();
    }

    private static IEnumerable<JsonElement> Queries(JsonElement pageProps)
    {
        return Items(Property(Property(pageProps, "dehydratedState"), "queries"));
    }

    private static JsonElement QueryData(IEnumerable<JsonElement> queries, string name)
    {
        return queries.Where(query => QueryName(query) == name)
            .Select(query => Property(Property(query, "state"), "data"))
            .FirstOrDefault();
    }

    private static string? QueryName(JsonElement query)
    {
        JsonElement key = Property(query, "queryKey");
        return key.ValueKind == JsonValueKind.Array && key.GetArrayLength() > 0 && key[0].ValueKind == JsonValueKind.String
            ? key[0].GetString() : null;
    }

    private static Dictionary<string, string> QueryArguments(JsonElement query)
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal);
        JsonElement key = Property(query, "queryKey");
        if (key.ValueKind != JsonValueKind.Array || key.GetArrayLength() < 2 || key[1].ValueKind != JsonValueKind.String)
            return arguments;

        foreach (string pair in key[1].GetString()!.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int separator = pair.IndexOf('=', StringComparison.Ordinal);
            if (separator > 0)
                arguments.TryAdd(Uri.UnescapeDataString(pair[..separator]), Uri.UnescapeDataString(pair[(separator + 1)..]));
        }

        return arguments;
    }

    private static string TransactionKey(Realt24TransactionType transaction)
    {
        return transaction == Realt24TransactionType.Rent ? "rent" : "sale";
    }

    private static string CurrencyCode(Realt24CurrencyType currency)
    {
        return currency.ToString().ToUpperInvariant();
    }

    private static string CatalogUrl(Realt24TransactionType transaction, int page)
    {
        string first = transaction == Realt24TransactionType.Rent ? Realt24SourceAdapter.RentCatalog : Realt24SourceAdapter.SaleCatalog;
        return page > 1 ? first + "?page=" + page.ToString(CultureInfo.InvariantCulture) : first;
    }

    private static string ListingUrl(string id)
    {
        return "https://" + Realt24SourceAdapter.Host + ListingPath + id + "/";
    }

    private static bool IsPublic(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort
            && url.IdnHost == Realt24SourceAdapter.Host && url.UserInfo.Length == 0 && url.Fragment.Length == 0;
    }

    private static CatalogRef? CatalogPage(Uri url)
    {
        if (!IsPublic(url))
            return null;

        string path = url.AbsolutePath.EndsWith('/') ? url.AbsolutePath : url.AbsolutePath + "/";
        Realt24TransactionType? transaction = path switch
        {
            Realt24SourceAdapter.RentPath => Realt24TransactionType.Rent,
            Realt24SourceAdapter.SalePath => Realt24TransactionType.Sale,
            _ => null,
        };

        if (transaction is null)
            return null;
        if (url.Query.Length == 0)
            return new(transaction.Value, 1);

        return url.Query.StartsWith("?page=", StringComparison.Ordinal)
            && int.TryParse(url.Query.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int page) && page > 0
                ? new(transaction.Value, page) : null;
    }

    private static string? ListingId(Uri url)
    {
        if (!IsPublic(url) || url.Query.Length != 0 || !url.AbsolutePath.StartsWith(ListingPath, StringComparison.Ordinal))
            return null;

        return NumericId(url.AbsolutePath[ListingPath.Length..].TrimEnd('/'));
    }

    private static string? NumericId(string? value)
    {
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number > 0
            ? number.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static JsonElement Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return default;

        try
        {
            using JsonDocument json = JsonDocument.Parse(text);
            return json.RootElement.Clone();
        }
        catch (JsonException)
        {
            return default;
        }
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
        return Realt24SourceFields.ReadText(Scalar(node, key), limit);
    }

    private static decimal? Number(JsonElement node, string key)
    {
        return decimal.TryParse(Scalar(node, key), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number)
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
        return DateTimeOffset.TryParse(Scalar(node, key), CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var instant)
            ? instant.ToUniversalTime() : null;
    }

    private static decimal? PositiveDecimal(string? value)
    {
        return decimal.TryParse(value?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture,
            out decimal number) && number > 0 ? number : null;
    }

    private static int? WholeNumber(string? value)
    {
        return int.TryParse(value?.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
            ? number : null;
    }

    private static IEnumerable<JsonElement> Items(JsonElement array)
    {
        return array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : [];
    }

    private static Result<CaptureReadResult> Invalid(string message)
    {
        return Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(message));
    }

    private readonly record struct CatalogRef(Realt24TransactionType TransactionType, int Page);
}
