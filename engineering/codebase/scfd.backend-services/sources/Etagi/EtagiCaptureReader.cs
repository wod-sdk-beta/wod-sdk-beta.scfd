using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using Capture = WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers.Capture;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Etagi;

/// <summary>Reads Etagi Tashkent's apartment catalogs and the structured fields of each ad from the page's embedded
/// <c>var data</c> state and its server-rendered blocks, without running any page script.</summary>
public sealed partial class EtagiCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "etagi-html@1";
    private const string StatePrefix = "var data=";
    private const string AfterSsrPrefix = "var afterSsrData=";
    private const string ApartmentClass = "flats";
    private const string TashkentCityId = "1706";
    private const string RepairLabel = "Ремонт";
    private const string UpdatedLabel = "Объявление изменено";
    private static readonly string[] TashkentNames = ["Ташкент", "Тошкент", "Tashkent", "Toshkent"];

    // The ad properties this version types, or leaves out as duplicates of a typed one (`_ticket_id` is `object_id`,
    // `address` is `address_id`, the `metro_*` scalars repeat the first station, `main_photo` is one of the photos).
    private static readonly HashSet<string> KnownProperties = new(StringComparer.Ordinal)
    {
        "object_id", "_object_id", "_ticket_id", "action_sl", "class", "type", "type_text", "object_type_id",
        "ticket_type_id", "status", "notes", "plate_notes", "price", "price_m2", "deposit", "square", "square_total",
        "square_kitchen", "rooms", "floor", "floors", "building_year", "deadline_y", "ondeadline", "keep", "wall_id",
        "studio", "studio_type", "isNewBuilding", "euro", "is_exclusive", "is_sell_off", "debt_transfer", "share_sale",
        "hasInstallment", "with_stuff", "online_showing", "rental_period", "short_period", "beds_count",
        "animals_allowed", "children_allowed", "for_students", "without_furniture", "komunal_cost", "komunal_counts",
        "komunal_heating", "meta", "house_num", "house_address_number", "la", "lo", "city_id", "city_district_id",
        "district_id", "street_id", "address_id", "address", "newhouses_id", "metro_stations", "metro_station_id",
        "metro_name", "metro_station", "time_to_metro", "metro_distance", "user_id", "office_id", "media", "has_videos",
        "main_photo", "ad_updated_at", "additional_meta",
    };

    // The additional_meta entries already typed, or repeating a typed flag as "yes"/"no".
    private static readonly HashSet<string> KnownMeta = new(StringComparer.Ordinal)
    {
        "ceiling_height", "komunal_cost", "komunal_counts", "komunal_heating",
    };

    /// <inheritdoc />
    public string Key => "etagi-tashkent";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return CatalogPage(destination) is not null || AdPage(destination) is not null;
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
            return Invalid("Use a public Etagi Tashkent apartment catalog or ad page.");

        AdRef? ad = AdPage(document.FinalUrl);
        CatalogRef? catalog = CatalogPage(document.FinalUrl);

        if (ad != AdPage(document.RequestUrl) || catalog != CatalogPage(document.RequestUrl))
            return Invalid("Etagi redirected to another ad or catalog page.");

        IDocument html = await new HtmlParser().ParseDocumentAsync(
            Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running, form[action*='captcha'], iframe[src*='captcha']") is not null)
            return Invalid("Etagi returned an access challenge.");

        JsonElement state = Script(html, StatePrefix);
        if (state.ValueKind != JsonValueKind.Object)
            return Invalid("The Etagi page carries no readable page state.");

        return ad is null ? Discover(catalog!.Value, state) : ReadAd(document, html, state, ad.Value);
    }

    private static Result<CaptureReadResult> Discover(CatalogRef catalog, JsonElement state)
    {
        string list = catalog.TransactionType == EtagiTransactionType.Sale ? "flats" : "rents";
        JsonElement filter = Property(Property(state, "filters"), list);
        JsonElement items = Property(Property(state, "lists"), list);

        if (Scalar(Property(state, "settings"), "url") != CatalogPath(catalog.TransactionType) || items.ValueKind != JsonValueKind.Array)
            return Invalid("The page is not the requested Etagi Tashkent apartment catalog.");

        int limit = WholeNumber(Scalar(filter, "limit")) ?? 0;
        int offset = WholeNumber(Scalar(filter, "offset")) ?? 0;
        if (limit <= 0 || offset != (catalog.Page - 1) * limit)
            return Invalid("The Etagi catalog did not return the requested page.");

        string deal = DealKey(catalog.TransactionType);
        var discovered = new List<DiscoveredUrl>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in Items(items))
        {
            if (NumericId(Scalar(item, "object_id")) is not { } id || !seen.Add(id)
                || Scalar(item, "action_sl") is { } itemDeal && itemDeal != deal
                || Scalar(item, "class") is { } itemClass && itemClass != ApartmentClass)
                continue;

            discovered.Add(new() { Url = AdUrl(catalog.TransactionType, id), ExternalKey = id });
        }

        if (discovered.Count == 0)
            return Invalid("The Etagi catalog page lists no ads.");

        if (WholeNumber(Scalar(filter, "count")) is { } count && (long)catalog.Page * limit < count)
            discovered.Add(new() { Url = CatalogUrl(catalog.TransactionType, catalog.Page + 1), IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discovered });
    }

    private Result<CaptureReadResult> ReadAd(FetchedDocument document, IDocument html, JsonElement state, AdRef ad)
    {
        JsonElement objects = Property(state, "objects");
        JsonElement flat = Property(objects, "flat");
        JsonElement pageData = Property(objects, "pageData");
        JsonElement meta = Property(flat, "meta");
        JsonElement extra = Property(flat, "additional_meta");
        string id = ad.Id;
        string? pageTitle = Normalized(html.QuerySelector("title")?.TextContent, EtagiSourceFields.TitleLimit);
        string? title = Normalized(html.QuerySelector("[data-testid='object_title']")?.TextContent, EtagiSourceFields.TitleLimit)
            ?? pageTitle;

        if (NumericId(Scalar(flat, "object_id")) != id || Scalar(pageData, "objectId") is { } pageId && NumericId(pageId) != id
            || title is null)
            return Invalid("The page did not identify the requested Etagi ad.");

        EtagiTransactionType? transaction = Scalar(flat, "action_sl") switch
        {
            "sale" => EtagiTransactionType.Sale,
            "lease" => EtagiTransactionType.Lease,
            _ => null,
        };
        string? city = Text(meta, "city", EtagiSourceFields.LabelLimit);
        bool inTashkent = city is not null ? TashkentNames.Contains(city) : Scalar(flat, "city_id") == TashkentCityId;

        if (transaction != ad.TransactionType || Scalar(flat, "class") != ApartmentClass || !inTashkent)
            return Invalid("The Etagi ad is not a Tashkent apartment in the catalog's deal type.");

        List<(string Label, string Value)> characteristics = Characteristics(html);
        List<(string Label, string Value)> rentalTerms = RentalTerms(html);
        IElement? price = html.QuerySelector("[data-testid='object_current_price']");
        string? period = Normalized(price?.NextElementSibling?.TextContent, EtagiSourceFields.LabelLimit);
        EtagiCurrencyType? currency = Scalar(Property(Property(state, "ui"), "activeCurrency"), "selected") switch
        {
            "UE" => EtagiCurrencyType.Ue,
            "RUB" => EtagiCurrencyType.Rub,
            "UZS" => EtagiCurrencyType.Uzs,
            _ => null,
        };
        string[] images = ImageUrls(objects, flat);
        string url = AdUrl(ad.TransactionType, id);

        var fields = new EtagiSourceFields
        {
            ExternalId = id,
            Url = url,
            LocaleType = Scalar(Property(state, "settings"), "lang") switch
            {
                "ru" => EtagiLocaleType.Ru,
                "en" => EtagiLocaleType.En,
                "uz" => EtagiLocaleType.Uz,
                _ => null,
            },
            Title = title,
            PageTitle = pageTitle,
            Description = EtagiSourceFields.ReadText(
                Scalar(flat, "notes") is { } notes ? PhoneNumber().Replace(notes, "[phone]") : null,
                EtagiSourceFields.DescriptionLimit),
            Status = Text(flat, "status", EtagiSourceFields.LabelLimit),
            TransactionType = transaction.Value,
            RealtyClass = ApartmentClass,
            ObjectType = Text(flat, "type", EtagiSourceFields.LabelLimit),
            ObjectTypeText = Text(flat, "type_text", EtagiSourceFields.LabelLimit),
            ObjectTypeId = WholeNumber(Scalar(flat, "object_type_id")),
            TicketTypeId = WholeNumber(Scalar(flat, "ticket_type_id")),
            PropertyId = NumericId(Scalar(flat, "_object_id")),
            PriceAmount = Number(flat, "price"),
            PriceCurrencyType = currency,
            PricePerSquareMetre = Number(flat, "price_m2"),
            PriceText = Normalized(price?.TextContent, EtagiSourceFields.PriceTextLimit),
            PricePeriodText = period is not null && period.StartsWith('/') ? Normalized(period[1..], EtagiSourceFields.LabelLimit) : null,
            Deposit = Number(flat, "deposit"),
            AreaSquareMetres = PositiveDecimal(Scalar(flat, "square")),
            TotalAreaSquareMetres = PositiveDecimal(Scalar(flat, "square_total")),
            KitchenAreaSquareMetres = PositiveDecimal(Scalar(flat, "square_kitchen")),
            CeilingHeightMetres = PositiveDecimal(Scalar(extra, "ceiling_height")),
            RoomCount = WholeNumber(Scalar(flat, "rooms")) is >= 0 and var rooms ? rooms : null,
            Floor = WholeNumber(Scalar(flat, "floor")),
            BuildingFloors = WholeNumber(Scalar(flat, "floors")) is > 0 and var floors ? floors : null,
            BuildingYear = WholeNumber(Scalar(flat, "building_year")) is > 0 and var year ? year : null,
            DeadlineYear = WholeNumber(Scalar(flat, "deadline_y")) is > 0 and var deadline ? deadline : null,
            OnDeadline = Boolean(flat, "ondeadline"),
            RepairTypeId = Text(flat, "keep", EtagiSourceFields.LabelLimit),
            RepairText = characteristics.Where(row => row.Label == RepairLabel).Select(row => row.Value).FirstOrDefault(),
            WallId = NumericId(Scalar(flat, "wall_id")),
            WallsText = Text(meta, "walls", EtagiSourceFields.LabelLimit),
            IsStudio = Boolean(flat, "studio"),
            StudioTypeId = WholeNumber(Scalar(flat, "studio_type")),
            IsNewBuilding = Boolean(flat, "isNewBuilding"),
            Euro = Boolean(flat, "euro"),
            IsExclusive = Boolean(flat, "is_exclusive"),
            IsSellOff = Boolean(flat, "is_sell_off"),
            DebtTransfer = Boolean(flat, "debt_transfer"),
            ShareSale = Boolean(flat, "share_sale"),
            HasInstallment = Boolean(flat, "hasInstallment"),
            WithStuff = Boolean(flat, "with_stuff"),
            OnlineShowing = Boolean(flat, "online_showing"),
            RentalPeriodId = WholeNumber(Scalar(flat, "rental_period")),
            ShortPeriod = Boolean(flat, "short_period"),
            BedsCount = WholeNumber(Scalar(flat, "beds_count")) is >= 0 and var beds ? beds : null,
            AnimalsAllowed = Boolean(flat, "animals_allowed"),
            ChildrenAllowed = Boolean(flat, "children_allowed"),
            ForStudents = Boolean(flat, "for_students"),
            WithoutFurniture = Boolean(flat, "without_furniture"),
            UtilitiesCost = Boolean(flat, "komunal_cost"),
            UtilitiesMeters = Boolean(flat, "komunal_counts"),
            UtilitiesHeating = Boolean(flat, "komunal_heating"),
            City = city,
            CityDistrict = Text(meta, "city_district", EtagiSourceFields.LabelLimit),
            District = Text(meta, "district", EtagiSourceFields.LabelLimit),
            Street = Text(meta, "street", EtagiSourceFields.LabelLimit),
            House = Text(flat, "house_num", EtagiSourceFields.LabelLimit) ?? Text(flat, "house_address_number", EtagiSourceFields.LabelLimit),
            NewComplex = Text(meta, "newcomplex", EtagiSourceFields.LabelLimit),
            AddressText = AddressText(html.QuerySelector("[data-testid='object_address']")),
            Latitude = Number(flat, "la"),
            Longitude = Number(flat, "lo"),
            CityId = NumericId(Scalar(flat, "city_id")),
            CityDistrictId = NumericId(Scalar(flat, "city_district_id")),
            DistrictId = NumericId(Scalar(flat, "district_id")),
            StreetId = NumericId(Scalar(flat, "street_id")),
            AddressId = NumericId(Scalar(flat, "address_id")),
            NewHousesId = NumericId(Scalar(flat, "newhouses_id")),
            Metros = Metros(Property(flat, "metro_stations")),
            TimeToMetroMinutes = WholeNumber(Scalar(flat, "time_to_metro")),
            MetroDistanceMetres = WholeNumber(Scalar(flat, "metro_distance")),
            AgentId = NumericId(Scalar(flat, "user_id")),
            OfficeId = NumericId(Scalar(flat, "office_id")),
            HasPhone = HasValue(Property(Property(objects, "realtor"), "phone")),
            PhotoCount = WholeNumber(Scalar(Property(flat, "media"), "photos")),
            HasVideos = Boolean(flat, "has_videos"),
            UpdatedAtText = UpdatedAtText(html),
            UpdatedAtUtc = Instant(flat, "ad_updated_at"),
            Breadcrumbs = Breadcrumbs(Script(html, AfterSsrPrefix), ad.TransactionType, id),
            ImageUrls = images,
            Attributes = Attributes(characteristics, rentalTerms, extra, flat),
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
                ["price"] = fields.PriceAmount,
                ["priceCurrency"] = currency switch
                {
                    EtagiCurrencyType.Ue => "USD",
                    EtagiCurrencyType.Rub => "RUB",
                    EtagiCurrencyType.Uzs => "UZS",
                    _ => null,
                },
                ["businessFunction"] = transaction == EtagiTransactionType.Lease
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
            OriginKey = $"{EtagiSourceAdapter.Host}:object:{id}",
            RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode,
            CapturedAtUtc = document.FetchedAtUtc,
            ContentType = document.ContentType,
            Body = document.Body,
            // The page shows only when the ad last changed, not when it was published.
            PublishedAtUtc = null,
            Locale = fields.LocaleType switch
            {
                EtagiLocaleType.Ru => "ru",
                EtagiLocaleType.En => "en",
                EtagiLocaleType.Uz => "uz",
                _ => null,
            },
            // The page carries no metric such as a view count, so the projection is the whole envelope.
            ContentProjection = sourceFields.GetRawText(),
            Structured = [product, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
            Media = images.Select((image, index) => new CaptureMedia
            {
                Url = image, Type = MediaType.Image, Position = index,
            }).ToArray(),
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture] });
    }

    private static List<(string Label, string Value)> Characteristics(IDocument html)
    {
        // Each row is an <li> whose text block holds a label span and a value span; the class names are hashed.
        var rows = new List<(string Label, string Value)>();
        foreach (IElement row in html.QuerySelectorAll("[data-testid='object_characteristics'] li"))
        {
            IElement? pair = row.QuerySelectorAll("*")
                .FirstOrDefault(element => element.Children.Count(child => child.LocalName == "span") >= 2);
            IElement[] spans = pair?.Children.Where(child => child.LocalName == "span").ToArray() ?? [];
            if (spans.Length >= 2
                && Normalized(spans[0].TextContent, EtagiSourceFields.AttributeNameLimit) is { } label
                && Normalized(spans[1].TextContent, EtagiSourceFields.AttributeValueLimit) is { } value)
                rows.Add((label, value));
        }

        return rows;
    }

    private static List<(string Label, string Value)> RentalTerms(IDocument html)
    {
        var rows = new List<(string Label, string Value)>();
        foreach (IElement term in html.QuerySelectorAll("[data-testid='rental_conditions'] dt"))
        {
            if (Normalized(term.TextContent, EtagiSourceFields.AttributeNameLimit) is { } label
                && term.NextElementSibling is { LocalName: "dd" } definition
                && Normalized(definition.TextContent, EtagiSourceFields.AttributeValueLimit) is { } value)
                rows.Add((label, value));
        }

        return rows;
    }

    private static string? AddressText(IElement? address)
    {
        // The address block's own text; the "on the map" button sits in a nested element.
        return address is null ? null
            : Normalized(string.Concat(address.ChildNodes.OfType<IText>().Select(text => text.Data)), EtagiSourceFields.LabelLimit);
    }

    private static string? UpdatedAtText(IDocument html)
    {
        string? text = html.QuerySelectorAll("[data-testid='object_description'] span")
            .Select(span => Normalized(span.TextContent, EtagiSourceFields.LabelLimit))
            .FirstOrDefault(text => text?.StartsWith(UpdatedLabel, StringComparison.Ordinal) == true);
        return text is null ? null : Normalized(text[UpdatedLabel.Length..].TrimStart(':', ' '), EtagiSourceFields.DateTextLimit);
    }

    private static string[] Breadcrumbs(JsonElement afterSsr, EtagiTransactionType transaction, string id)
    {
        JsonElement crumbs = Property(afterSsr, "serverBreadCrumbs");
        JsonElement trail = Property(crumbs, CatalogPath(transaction) + id + "/");
        return Items(trail)
            .Select(crumb => Text(crumb, "title", EtagiSourceFields.LabelLimit))
            .OfType<string>()
            .Take(EtagiSourceFields.BreadcrumbLimit)
            .ToArray();
    }

    private static SortedDictionary<string, string> Attributes(
        List<(string Label, string Value)> characteristics,
        List<(string Label, string Value)> rentalTerms,
        JsonElement extra,
        JsonElement flat)
    {
        var attributes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (label, value) in characteristics.Concat(rentalTerms))
            Add(attributes, label, value);

        if (extra.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in extra.EnumerateObject().Where(property => !KnownMeta.Contains(property.Name)))
                Add(attributes, $"meta.{property.Name}", Flatten(property.Value));
        }

        if (flat.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in flat.EnumerateObject().Where(property => !KnownProperties.Contains(property.Name)))
                Add(attributes, $"property.{property.Name}", Flatten(property.Value));
        }

        return attributes;
    }

    private static void Add(SortedDictionary<string, string> attributes, string name, string? value)
    {
        string? key = name.Trim();
        string? text = EtagiSourceFields.ReadText(value, EtagiSourceFields.AttributeValueLimit);
        if (attributes.Count < EtagiSourceFields.AttributeLimit && text is not null
            && key is { Length: > 0 and <= EtagiSourceFields.AttributeNameLimit } && !key.Contains('\0'))
            attributes.TryAdd(key, text);
    }

    private static string? Flatten(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array)
            return ScalarValue(value);

        string[] items = value.EnumerateArray().Select(ScalarValue).OfType<string>().ToArray();
        return items.Length == value.GetArrayLength() && items.Length > 0 ? string.Join(",", items) : null;
    }

    private static EtagiMetro[] Metros(JsonElement metros)
    {
        return Items(metros)
            .Select(metro => (Text(metro, "stationName", EtagiSourceFields.LabelLimit)
                ?? Text(metro, "name", EtagiSourceFields.LabelLimit)) is { } name
                ? new EtagiMetro
                {
                    Id = NumericId(Scalar(metro, "id")),
                    Name = name,
                    DistanceMetres = WholeNumber(Scalar(metro, "distance")),
                }
                : null)
            .OfType<EtagiMetro>()
            .Take(EtagiSourceFields.MetroLimit)
            .ToArray();
    }

    private static string[] ImageUrls(JsonElement objects, JsonElement flat)
    {
        string[] photos = Items(Property(Property(Property(objects, "groupedObjectMedia"), "byType"), "photos"))
            .Select(photo => PublicImage(Scalar(photo, "fname")))
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Take(EtagiSourceFields.ImageLimit)
            .ToArray();
        return photos.Length > 0 ? photos : new[] { PublicImage(Scalar(flat, "main_photo")) }.OfType<string>().ToArray();
    }

    private static string? PublicImage(string? image)
    {
        return Uri.TryCreate(image, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttps
            && url.IsDefaultPort && url.UserInfo.Length == 0 && url.AbsoluteUri.Length <= EtagiSourceFields.UrlLimit
                ? url.AbsoluteUri : null;
    }

    private static JsonElement Script(IDocument html, string prefix)
    {
        string? text = html.QuerySelectorAll("script")
            .Select(script => script.TextContent.Trim())
            .FirstOrDefault(text => text.StartsWith(prefix, StringComparison.Ordinal));
        return text is null ? default : Parse(text[prefix.Length..].TrimEnd(';', ' ', '\t', '\r', '\n'));
    }

    private static string DealKey(EtagiTransactionType transaction)
    {
        return transaction == EtagiTransactionType.Sale ? "sale" : "lease";
    }

    private static string CatalogPath(EtagiTransactionType transaction)
    {
        return transaction == EtagiTransactionType.Sale ? EtagiSourceAdapter.SalePath : EtagiSourceAdapter.RentPath;
    }

    private static string CatalogUrl(EtagiTransactionType transaction, int page)
    {
        string first = transaction == EtagiTransactionType.Sale ? EtagiSourceAdapter.SaleCatalog : EtagiSourceAdapter.RentCatalog;
        return page > 1 ? first + "?page=" + page.ToString(CultureInfo.InvariantCulture) : first;
    }

    private static string AdUrl(EtagiTransactionType transaction, string id)
    {
        return "https://" + EtagiSourceAdapter.Host + CatalogPath(transaction) + id + "/";
    }

    private static bool IsPublic(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort
            && url.IdnHost == EtagiSourceAdapter.Host && url.UserInfo.Length == 0 && url.Fragment.Length == 0;
    }

    private static EtagiTransactionType? PathTransaction(string path)
    {
        return path switch
        {
            EtagiSourceAdapter.SalePath => EtagiTransactionType.Sale,
            EtagiSourceAdapter.RentPath => EtagiTransactionType.Lease,
            _ => null,
        };
    }

    private static CatalogRef? CatalogPage(Uri url)
    {
        if (!IsPublic(url))
            return null;

        string path = url.AbsolutePath.EndsWith('/') ? url.AbsolutePath : url.AbsolutePath + "/";
        if (PathTransaction(path) is not { } transaction)
            return null;
        if (url.Query.Length == 0)
            return new(transaction, 1);

        return url.Query.StartsWith("?page=", StringComparison.Ordinal)
            && int.TryParse(url.Query.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int page) && page > 0
                ? new(transaction, page) : null;
    }

    private static AdRef? AdPage(Uri url)
    {
        if (!IsPublic(url) || url.Query.Length != 0)
            return null;

        foreach (EtagiTransactionType transaction in new[] { EtagiTransactionType.Sale, EtagiTransactionType.Lease })
        {
            string prefix = CatalogPath(transaction);
            if (!url.AbsolutePath.StartsWith(prefix, StringComparison.Ordinal))
                continue;

            string rest = url.AbsolutePath[prefix.Length..];
            string digits = rest.EndsWith('/') ? rest[..^1] : rest;
            if (NumericId(digits) is { } id && digits == id)
                return new(transaction, id);
        }

        return null;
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

    private static string? ScalarValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String when value.GetString()?.Trim() is { Length: > 0 } text => text,
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
    }

    private static string? Scalar(JsonElement node, string key)
    {
        return ScalarValue(Property(node, key));
    }

    private static bool HasValue(JsonElement value)
    {
        return value.ValueKind switch
        {
            JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
            JsonValueKind.Number or JsonValueKind.Object => true,
            JsonValueKind.Array => value.GetArrayLength() > 0,
            _ => false,
        };
    }

    private static string? Text(JsonElement node, string key, int limit)
    {
        return EtagiSourceFields.ReadText(Scalar(node, key), limit);
    }

    private static string? Normalized(string? text, int limit)
    {
        return text is null ? null : EtagiSourceFields.ReadText(Whitespace().Replace(text, " "), limit);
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

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    // An Uzbek number with its +998 code, or a local nine-digit number written in separated groups.
    [GeneratedRegex(@"(?<!\d)(?:\+?998[\s\-()]*\d{2}[\s\-()]*\d{3}[\s\-]*\d{2}[\s\-]*\d{2}|\(?\d{2}\)?[\s\-]\d{3}[\s\-]\d{2}[\s\-]\d{2})(?!\d)")]
    private static partial Regex PhoneNumber();

    private readonly record struct CatalogRef(EtagiTransactionType TransactionType, int Page);

    private readonly record struct AdRef(EtagiTransactionType TransactionType, string Id);
}
