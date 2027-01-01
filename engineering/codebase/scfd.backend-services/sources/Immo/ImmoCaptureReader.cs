using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Immo;

/// <summary>Reads Immo's apartment and complex catalogs and each complex page from Nuxt state and JSON-LD.</summary>
/// <remarks>An apartment has no page of its own, so each is captured from the catalog page that lists it.</remarks>
public sealed partial class ImmoCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "immo-nuxt@1";
    private const string Site = "Immo";
    private const string NuxtPrefix = "window.__NUXT__=";
    private const string ComplexPathPrefix = "/novostroyki/zhk-";
    private const string RegionSlug = "tashkent";
    private const string ApartmentsApi = "/api/v1/apartments";
    private const string BuildingsApi = "/api/v1/buildings";
    private const string FilesHost = "main.immo.uz";
    private static readonly Uri FilesRoot = new("https://" + FilesHost + "/uploads/");

    // The properties this version types or deliberately leaves out (contact numbers sit under organization).
    private static readonly HashSet<string> KnownApartmentProperties = new(StringComparer.Ordinal)
    {
        "id", "slug", "slug_id", "name", "name_ru", "name_uz", "description", "description_ru", "description_uz", "image",
        "images", "preview", "previews", "price", "price_per_meter", "currency", "currency_ru", "currency_uz",
        "is_price_from", "has_mortgage", "availability", "updated_at", "updated_at_ru", "updated_at_uz", "product",
        "organization", "location", "metros",
    };

    private static readonly HashSet<string> KnownComplexProperties = new(StringComparer.Ordinal)
    {
        "id", "slug", "slug_id", "name", "name_ru", "name_uz", "location", "min_price", "max_price", "min_price_per_meter",
        "max_price_per_meter", "currency", "currency_ru", "currency_uz", "class_name", "class_name_ru", "class_name_uz",
        "rental_period", "rental_period_label", "rental_period_ru", "rental_period_uz", "availability", "organization",
        "metros", "image", "images", "preview", "previews", "apartments",
    };

    /// <inheritdoc />
    public string Key => "immo-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return CatalogPage(destination) is not null || ComplexPage(destination) is not null;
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
            return Refused(ImmoTexts.AddressRequired);

        CatalogRef? catalog = CatalogPage(document.FinalUrl);
        ComplexRef? complex = ComplexPage(document.FinalUrl);

        if (catalog != CatalogPage(document.RequestUrl) || complex != ComplexPage(document.RequestUrl))
            return Refused(ImmoTexts.Redirected);

        IDocument html = await new HtmlParser().ParseDocumentAsync(
            Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running") is not null)
            return Refused(PageTexts.Challenged.ToError(AppErrorType.Validation, [("site", Site)]));

        string? script = html.Scripts.Select(element => element.TextContent.Trim())
            .FirstOrDefault(text => text.StartsWith(NuxtPrefix, StringComparison.Ordinal));
        JsonElement state = ImmoNuxtState.Decode(script);
        if (state.ValueKind != JsonValueKind.Object)
            return Refused(ImmoTexts.StateMissing);
        if (SourceJson.Scalar(state, "path") != document.FinalUrl.PathAndQuery)
            return Refused(ImmoTexts.AddressNotRendered);

        ImmoLocaleType? locale = html.DocumentElement?.GetAttribute("lang")?.Trim().ToLowerInvariant() switch
        {
            "ru" => ImmoLocaleType.Ru,
            "uz" => ImmoLocaleType.Uz,
            _ => null,
        };

        if (complex is not null)
            return ReadComplex(document, html, state, complex.Value, locale);

        return catalog!.Value.Type == ImmoType.Apartment
            ? ReadApartments(document, state, catalog.Value.Page, locale)
            : DiscoverComplexes(state, catalog.Value.Page);
    }

    private Result<CaptureReadResult> ReadApartments(
        FetchedDocument document,
        JsonElement state,
        int page,
        ImmoLocaleType? locale)
    {
        JsonElement result = ApiPage(state, ApartmentsApi, page);
        if (result.ValueKind != JsonValueKind.Object)
            return Refused(ImmoTexts.ApartmentPageOther);

        var captures = new List<Capture>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in SourceJson.Items(SourceJson.Property(result, "data")))
        {
            if (NumericId(SourceJson.Scalar(item, "id")) is not { } id || !seen.Add(id)
                || SourceJson.Scalar(SourceJson.Property(item, "location"), "slug") != RegionSlug)
                continue;

            if (Apartment(document, item, id, locale) is { } capture)
                captures.Add(capture);
        }

        if (captures.Count == 0)
            return Refused(ImmoTexts.ApartmentPageEmpty);

        return Result<CaptureReadResult>.Ok(new()
        {
            Captures = captures,
            Discovered = HasNext(result, page) ? [new() { Url = CatalogUrl(ImmoType.Apartment, page + 1), IsListing = true }] : [],
        });
    }

    private Result<CaptureReadResult> DiscoverComplexes(JsonElement state, int page)
    {
        JsonElement result = ApiPage(state, BuildingsApi, page);
        if (result.ValueKind != JsonValueKind.Object)
            return Refused(ImmoTexts.ComplexPageOther);

        var discovered = new List<DiscoveredUrl>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in SourceJson.Items(SourceJson.Property(result, "data")))
        {
            if (NumericId(SourceJson.Scalar(item, "id")) is not { } id || SourceJson.Scalar(item, "slug") is not { } slug
                || SourceJson.Scalar(SourceJson.Property(item, "location"), "slug") != RegionSlug)
                continue;

            string url = ComplexUrl(slug, id);
            if (seen.Add(id) && IsAllowed(new Uri(url)))
                discovered.Add(new()
                {
                    Url = url, ExternalKey = ExternalKey(ImmoType.Complex, id),
                    Title = Text(item, "name", ImmoSourceFields.TitleLimit),
                });
        }

        if (discovered.Count == 0)
            return Refused(ImmoTexts.ComplexPageEmpty);

        if (HasNext(result, page))
            discovered.Add(new() { Url = CatalogUrl(ImmoType.Complex, page + 1), IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discovered });
    }

    private Capture? Apartment(
        FetchedDocument document,
        JsonElement item,
        string id,
        ImmoLocaleType? locale)
    {
        string? title = Text(item, "name", ImmoSourceFields.TitleLimit);
        string? slug = SourceJson.Scalar(item, "slug");
        if (title is null || slug is null)
            return null;

        var warnings = new List<string>();
        JsonElement complex = SourceJson.Property(item, "product");
        JsonElement seller = SourceJson.Property(item, "organization");
        JsonElement location = SourceJson.Property(item, "location");
        string? complexId = NumericId(SourceJson.Scalar(complex, "id"));
        string? complexSlug = SourceJson.Scalar(complex, "slug");
        Match area = AreaInTitle().Match(title);
        Match rooms = RoomsInTitle().Match(title);
        Match floors = FloorsInTitle().Match(title);
        string url = ApartmentUrl(slug, id);
        string[] images = new[] { SourceJson.Scalar(item, "image") }.Concat(SourceJson.Items(SourceJson.Property(item, "images")).Select(image => SourceJson.Scalar(image)))
            .Select(FileUrl).OfType<string>().Distinct(StringComparer.Ordinal).Take(ImmoSourceFields.ImageLimit).ToArray();
        (string? currencyLabel, ImmoCurrencyType? currency) = Currency(item);

        var fields = new ImmoSourceFields
        {
            Type = ImmoType.Apartment,
            ExternalId = id,
            Url = url,
            Slug = ImmoSourceFields.ReadText(slug, ImmoSourceFields.LabelLimit),
            LocaleType = locale,
            Title = title,
            TitleUz = Text(item, "name_uz", ImmoSourceFields.TitleLimit),
            Description = Text(item, "description", ImmoSourceFields.DescriptionLimit),
            DescriptionUz = Text(item, "description_uz", ImmoSourceFields.DescriptionLimit),
            PriceAmount = Price(item, "price", "priceAmount", warnings),
            PricePerSquareMetre = Price(item, "price_per_meter", "pricePerSquareMetre", warnings),
            CurrencyLabel = currencyLabel,
            CurrencyType = currency,
            IsPriceFrom = SourceJson.Boolean(item, "is_price_from"),
            HasMortgage = SourceJson.Boolean(item, "has_mortgage"),
            Availability = Text(item, "availability", ImmoSourceFields.LabelLimit),
            AreaSquareMetres = area.Success ? SourceNumbers.PositiveDecimal(area.Groups["area"].Value) : null,
            RoomCount = rooms.Success ? SourceNumbers.WholeNumber(rooms.Groups["rooms"].Value) : null,
            Floor = floors.Success && floors.Groups["floor"].Success ? SourceNumbers.WholeNumber(floors.Groups["floor"].Value) : null,
            BuildingFloors = floors.Success && SourceNumbers.WholeNumber(floors.Groups["floors"].Value) is > 0 and var total ? total : null,
            UpdatedText = Text(item, "updated_at", ImmoSourceFields.DateTextLimit),
            ComplexId = complexId,
            ComplexSlug = ImmoSourceFields.ReadText(complexSlug, ImmoSourceFields.LabelLimit),
            ComplexName = Text(complex, "name", ImmoSourceFields.TitleLimit),
            ComplexUrl = complexId is not null && complexSlug is not null && ComplexPage(new Uri(ComplexUrl(complexSlug, complexId))) is not null
                ? ComplexUrl(complexSlug, complexId) : null,
            HandoverText = Text(complex, "rental_period", ImmoSourceFields.LabelLimit),
            SellerId = NumericId(SourceJson.Scalar(seller, "id")),
            SellerSlug = Text(seller, "slug", ImmoSourceFields.LabelLimit),
            SellerType = Text(SourceJson.Property(seller, "type"), "slug", ImmoSourceFields.LabelLimit),
            SellerTypeLabel = Text(SourceJson.Property(seller, "type"), "label", ImmoSourceFields.LabelLimit),
            SellerLogoUrl = FileUrl(SourceJson.Scalar(seller, "logo")),
            HasPhone = HasPhone(seller),
            RegionSlug = Text(location, "slug", ImmoSourceFields.LabelLimit),
            City = Text(location, "region_name", ImmoSourceFields.LabelLimit),
            District = Text(location, "district_name", ImmoSourceFields.LabelLimit),
            DistrictUz = Text(location, "district_name_uz", ImmoSourceFields.LabelLimit),
            Address = Text(location, "address", ImmoSourceFields.LabelLimit),
            AddressUz = Text(location, "address_uz", ImmoSourceFields.LabelLimit),
            Landmark = Text(location, "landmark", ImmoSourceFields.LabelLimit),
            Latitude = SourceJson.Number(location, "latitude"),
            Longitude = SourceJson.Number(location, "longitude"),
            MapImageUrl = FileUrl(SourceJson.Scalar(location, "map_image")),
            Metros = Metros(SourceJson.Property(item, "metros")),
            Layouts = [],
            Offers = [],
            Promotions = [],
            ImageUrls = images,
            Attributes = Attributes([], item, KnownApartmentProperties),
        };

        if (images.Length == 0)
            warnings.Add("photos_not_extracted");
        warnings.Add("publication_time_unresolved");
        JsonElement product = Product(fields, new Dictionary<string, object?>
        {
            ["@type"] = "Offer",
            ["price"] = fields.PriceAmount,
            ["priceCurrency"] = fields.PriceAmount is null ? null : CurrencyCode(fields.CurrencyType),
            ["businessFunction"] = "http://purl.org/goodrelations/v1#Sell",
        });
        return Build(document, fields, product, warnings);
    }

    private Result<CaptureReadResult> ReadComplex(
        FetchedDocument document,
        IDocument html,
        JsonElement state,
        ComplexRef page,
        ImmoLocaleType? locale)
    {
        JsonElement[] entries = Entries(state).ToArray();
        JsonElement building = entries.Select(entry => SourceJson.Property(entry, "data"))
            .FirstOrDefault(data => data.ValueKind == JsonValueKind.Object && SourceJson.Scalar(data, "id") == page.Id
                && SourceJson.Property(data, "location").ValueKind == JsonValueKind.Object);
        string? title = Text(building, "name", ImmoSourceFields.TitleLimit);
        string slug = SourceJson.Scalar(building, "slug") ?? page.Slug;

        if (building.ValueKind != JsonValueKind.Object || title is null)
            return Refused(ImmoTexts.ComplexUnidentified);
        if (SourceJson.Scalar(SourceJson.Property(building, "location"), "slug") != RegionSlug)
            return Refused(ImmoTexts.ComplexElsewhere);

        var warnings = new List<string>();
        JsonElement details = entries.Select(entry => SourceJson.Property(entry, "data"))
            .FirstOrDefault(data => SourceJson.Property(data, "attributes").ValueKind == JsonValueKind.Array
                && SourceJson.Property(data, "description").ValueKind != JsonValueKind.Undefined);
        JsonElement gallery = entries.Select(entry => SourceJson.Property(entry, "data"))
            .FirstOrDefault(data => SourceJson.Property(data, "grouped").ValueKind == JsonValueKind.Array || SourceJson.Scalar(data, "main") is not null);
        JsonElement offersPage = entries
            .Where(entry => ApiPath(entry) == $"{BuildingsApi}/{slug}/apartments")
            .OrderByDescending(entry => SourceNumbers.WholeNumber(SourceJson.Scalar(SourceJson.Property(entry, "meta"), "per_page")) ?? 0)
            .FirstOrDefault();
        JsonElement promotions = entries.Select(entry => SourceJson.Property(entry, "data"))
            .FirstOrDefault(data => SourceJson.Items(data).Any(item => SourceJson.Scalar(item, "announcement") is not null && SourceJson.Scalar(item, "type") is not null));
        Dictionary<string, (string Label, string Value)> characteristics = Characteristics(SourceJson.Property(details, "attributes"));
        JsonElement seller = SourceJson.Property(building, "organization");
        JsonElement location = SourceJson.Property(building, "location");
        JsonElement offer = JsonLdOffer(html);
        string url = ComplexUrl(slug, page.Id);
        string[] images = new[] { SourceJson.Scalar(gallery, "main") }
            .Concat(SourceJson.Items(SourceJson.Property(gallery, "grouped")).Select(image => SourceJson.Scalar(image, "src")))
            .Select(FileUrl).OfType<string>().Distinct(StringComparer.Ordinal).Take(ImmoSourceFields.ImageLimit).ToArray();
        string? handover = SourceJson.Scalar(building, "rental_period");
        (string? currencyLabel, ImmoCurrencyType? currency) = Currency(building);

        var fields = new ImmoSourceFields
        {
            Type = ImmoType.Complex,
            ExternalId = page.Id,
            Url = url,
            Slug = ImmoSourceFields.ReadText(slug, ImmoSourceFields.LabelLimit),
            LocaleType = locale,
            Title = title,
            TitleUz = Text(building, "name_uz", ImmoSourceFields.TitleLimit),
            Description = HtmlText(SourceJson.Scalar(details, "description"), ImmoSourceFields.DescriptionLimit),
            DescriptionUz = HtmlText(SourceJson.Scalar(details, "description_uz"), ImmoSourceFields.DescriptionLimit),
            MinPrice = Price(building, "min_price", "minPrice", warnings),
            MaxPrice = Price(building, "max_price", "maxPrice", warnings),
            MinPricePerSquareMetre = Price(building, "min_price_per_meter", "minPricePerSquareMetre", warnings),
            MaxPricePerSquareMetre = Price(building, "max_price_per_meter", "maxPricePerSquareMetre", warnings),
            CurrencyLabel = currencyLabel,
            CurrencyType = currency,
            Availability = Text(building, "availability", ImmoSourceFields.LabelLimit),
            HandoverText = Text(building, "rental_period_label", ImmoSourceFields.LabelLimit)
                ?? (Date(handover) is null ? ImmoSourceFields.ReadText(handover, ImmoSourceFields.LabelLimit) : null),
            HandoverDate = Date(handover),
            ClassName = Text(building, "class_name", ImmoSourceFields.LabelLimit),
            SellerId = NumericId(SourceJson.Scalar(seller, "id")),
            SellerSlug = Text(seller, "slug", ImmoSourceFields.LabelLimit),
            SellerType = Text(SourceJson.Property(seller, "type"), "slug", ImmoSourceFields.LabelLimit),
            SellerTypeLabel = Text(SourceJson.Property(seller, "type"), "label", ImmoSourceFields.LabelLimit),
            SellerLogoUrl = FileUrl(SourceJson.Scalar(seller, "logo")),
            DeveloperName = Text(seller, "name", ImmoSourceFields.LabelLimit),
            DeveloperFinishedProjects = SourceNumbers.WholeNumber(SourceJson.Scalar(seller, "finished_projects")),
            DeveloperInProgressProjects = SourceNumbers.WholeNumber(SourceJson.Scalar(seller, "in_progress_projects")),
            HasPhone = HasPhone(seller),
            RegionSlug = Text(location, "slug", ImmoSourceFields.LabelLimit),
            City = Text(location, "region_name", ImmoSourceFields.LabelLimit),
            District = Text(location, "district_name", ImmoSourceFields.LabelLimit),
            DistrictUz = Text(location, "district_name_uz", ImmoSourceFields.LabelLimit),
            Address = Text(location, "address", ImmoSourceFields.LabelLimit),
            AddressUz = Text(location, "address_uz", ImmoSourceFields.LabelLimit),
            Landmark = Text(location, "landmark", ImmoSourceFields.LabelLimit),
            Latitude = SourceJson.Number(location, "latitude"),
            Longitude = SourceJson.Number(location, "longitude"),
            MapImageUrl = FileUrl(SourceJson.Scalar(location, "map_image")),
            Metros = Metros(SourceJson.Property(building, "metros")),
            Layouts = Layouts(entries, warnings),
            Offers = Offers(SourceJson.Property(offersPage, "data"), warnings),
            OfferCount = SourceNumbers.WholeNumber(SourceJson.Scalar(SourceJson.Property(offersPage, "meta"), "total")),
            Promotions = Promotions(promotions),
            WallMaterial = Characteristic(characteristics, "wall"),
            Finishing = Characteristic(characteristics, "finishing"),
            CeilingHeightText = Characteristic(characteristics, "ceiling-height"),
            FloorsText = Characteristic(characteristics, "floors"),
            SiteAreaText = Characteristic(characteristics, "area"),
            HousingCount = SourceNumbers.WholeNumber(Characteristic(characteristics, "number-of-housings")),
            HasUndergroundParking = IsPresent(Characteristic(characteristics, "underground-parking")),
            HasSecurity = IsPresent(Characteristic(characteristics, "security")),
            HasCommercialRoom = IsPresent(Characteristic(characteristics, "commercial-room")),
            JsonLdLowPrice = Price(offer, "lowPrice", "jsonLdLowPrice", warnings),
            JsonLdHighPrice = Price(offer, "highPrice", "jsonLdHighPrice", warnings),
            JsonLdOfferCount = SourceNumbers.WholeNumber(SourceJson.Scalar(offer, "offerCount")),
            JsonLdPriceCurrency = Text(offer, "priceCurrency", ImmoSourceFields.LabelLimit),
            JsonLdPriceValidUntil = ContentSourcePostDates.Instant(SourceJson.Scalar(offer, "priceValidUntil")),
            ImageUrls = images,
            Attributes = Attributes(characteristics, building, KnownComplexProperties),
        };

        if (images.Length == 0)
            warnings.Add("photos_not_extracted");
        warnings.Add("publication_time_unresolved");
        JsonElement product = Product(fields, new Dictionary<string, object?>
        {
            ["@type"] = "AggregateOffer",
            ["lowPrice"] = fields.MinPrice,
            ["highPrice"] = fields.MaxPrice,
            ["offerCount"] = fields.OfferCount ?? fields.JsonLdOfferCount,
            ["priceCurrency"] = fields.MinPrice is null && fields.MaxPrice is null ? null : CurrencyCode(fields.CurrencyType),
            ["businessFunction"] = "http://purl.org/goodrelations/v1#Sell",
        });
        return Result<CaptureReadResult>.Ok(new() { Captures = [Build(document, fields, product, warnings)] });
    }

    private Capture Build(
        FetchedDocument document,
        ImmoSourceFields fields,
        JsonElement product,
        List<string> warnings)
    {
        JsonElement sourceFields = fields.ToEnvelope(ParserVersion);
        string kind = fields.Type == ImmoType.Apartment ? "apartment" : "complex";
        return new()
        {
            ExternalKey = ExternalKey(fields.Type, fields.ExternalId),
            Url = fields.Url,
            OriginKey = $"{ImmoSourceAdapter.Host}:{kind}:{fields.ExternalId}",
            RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode,
            CapturedAtUtc = document.FetchedAtUtc,
            ContentType = document.ContentType,
            Body = document.Body,
            PublishedAtUtc = null,
            Locale = fields.LocaleType switch { ImmoLocaleType.Ru => "ru", ImmoLocaleType.Uz => "uz-Latn", _ => null },
            // The relative "updated" label moves daily without a content change, so it stays out of the projection.
            ContentProjection = (fields with { UpdatedText = null }).ToEnvelope(ParserVersion).GetRawText(),
            Structured = [product, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
            Media = fields.ImageUrls.Select((image, index) => new CaptureMedia
            {
                Url = image, Type = MediaType.Image, Position = index,
            }).ToArray(),
            Warnings = warnings.Distinct(StringComparer.Ordinal).ToArray(),
        };
    }

    private static JsonElement Product(ImmoSourceFields fields, Dictionary<string, object?> offer)
    {
        return JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product",
            ["name"] = fields.Title,
            ["description"] = fields.Description,
            ["url"] = fields.Url,
            ["image"] = fields.ImageUrls,
            ["offers"] = offer,
            ["location"] = new Dictionary<string, object?>
            {
                ["address"] = new Dictionary<string, object?>
                {
                    ["@type"] = "PostalAddress",
                    ["streetAddress"] = fields.Address,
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
    }

    private static ImmoLayout[] Layouts(JsonElement[] entries, List<string> warnings)
    {
        static bool IsLayouts(JsonElement data)
        {
            return SourceJson.Items(data).Any(item => SourceJson.Scalar(item, "price_range") is not null && SourceJson.Property(item, "rooms_count").ValueKind != JsonValueKind.Undefined);
        }

        // The grouped layouts sit at the top of the state or one object deeper, beside the apartments they group.
        JsonElement groups = entries.Select(entry => SourceJson.Property(entry, "data")).FirstOrDefault(IsLayouts);
        if (groups.ValueKind == JsonValueKind.Undefined)
            groups = entries.Where(entry => entry.ValueKind == JsonValueKind.Object)
                .SelectMany(entry => entry.EnumerateObject().Select(property => SourceJson.Property(property.Value, "data")))
                .FirstOrDefault(IsLayouts);

        return SourceJson.Items(groups)
            .Select(group =>
            {
                string? name = Text(group, "name", ImmoSourceFields.LabelLimit);
                if (name is null)
                    return null;

                string? range = Text(group, "price_range", ImmoSourceFields.LabelLimit);
                decimal?[] bounds = range is null ? [] : Amounts().Matches(range)
                    .Select(match => PositiveOrZero(match.Value)).ToArray();
                return new ImmoLayout
                {
                    Name = name,
                    RoomCount = SourceNumbers.WholeNumber(SourceJson.Scalar(group, "rooms_count")),
                    OfferCountText = Text(group, "rooms_count_label", ImmoSourceFields.LabelLimit),
                    PriceRangeText = range,
                    LowPrice = NonZero(bounds.ElementAtOrDefault(0), "layouts.lowPrice", warnings),
                    HighPrice = NonZero(bounds.ElementAtOrDefault(1), "layouts.highPrice", warnings),
                    MinAreaSquareMetres = SourceNumbers.PositiveDecimal(SourceJson.Scalar(group, "min_area")),
                };
            })
            .OfType<ImmoLayout>()
            .Take(ImmoSourceFields.LayoutLimit)
            .ToArray();
    }

    private static ImmoOffer[] Offers(JsonElement offers, List<string> warnings)
    {
        return SourceJson.Items(offers)
            .Select(offer => NumericId(SourceJson.Scalar(offer, "id")) is { } id
                ? new ImmoOffer
                {
                    Id = id,
                    Title = Text(offer, "name", ImmoSourceFields.TitleLimit),
                    PriceAmount = Price(offer, "price", "offers.priceAmount", warnings),
                    PricePerSquareMetre = Price(offer, "price_per_meter", "offers.pricePerSquareMetre", warnings),
                    IsPriceFrom = SourceJson.Boolean(offer, "is_price_from"),
                    HasMortgage = SourceJson.Boolean(offer, "has_mortgage"),
                    AreaSquareMetres = SourceNumbers.PositiveDecimal(SourceJson.Scalar(offer, "area")),
                    RoomsText = Text(offer, "rooms_count", ImmoSourceFields.LabelLimit),
                    FloorText = Text(offer, "floor", ImmoSourceFields.LabelLimit),
                    BuildingFloors = SourceNumbers.WholeNumber(SourceJson.Scalar(offer, "total_floors")) is > 0 and var floors ? floors : null,
                    HandoverText = Text(offer, "rental_period", ImmoSourceFields.LabelLimit),
                    Finishing = Text(offer, "finishing_name", ImmoSourceFields.LabelLimit),
                }
                : null)
            .OfType<ImmoOffer>()
            .DistinctBy(offer => offer.Id)
            .Take(ImmoSourceFields.OfferLimit)
            .ToArray();
    }

    private static ImmoPromotion[] Promotions(JsonElement promotions)
    {
        return SourceJson.Items(promotions)
            .Select(promotion => Text(promotion, "name", ImmoSourceFields.LabelLimit) is { } name
                ? new ImmoPromotion
                {
                    Type = Text(promotion, "type", ImmoSourceFields.LabelLimit),
                    Name = name,
                    Announcement = Text(promotion, "announcement", ImmoSourceFields.LabelLimit),
                    Description = Text(promotion, "description", ImmoSourceFields.AttributeValueLimit),
                    ActiveUntil = Text(promotion, "active_until", ImmoSourceFields.DateTextLimit),
                }
                : null)
            .OfType<ImmoPromotion>()
            .Take(ImmoSourceFields.PromotionLimit)
            .ToArray();
    }

    private static ImmoMetro[] Metros(JsonElement metros)
    {
        return SourceJson.Items(metros)
            .Select(metro => Text(metro, "slug", ImmoSourceFields.LabelLimit) is { } slug
                ? new ImmoMetro
                {
                    Id = NumericId(SourceJson.Scalar(metro, "id")),
                    Slug = slug,
                    Name = Text(metro, "name", ImmoSourceFields.LabelLimit),
                    DistanceMetres = SourceNumbers.WholeNumber(SourceJson.Scalar(metro, "distance")),
                    LineNumber = SourceNumbers.WholeNumber(SourceJson.Scalar(SourceJson.Property(metro, "line"), "value")),
                    LineName = Text(SourceJson.Property(metro, "line"), "label", ImmoSourceFields.LabelLimit),
                }
                : null)
            .OfType<ImmoMetro>()
            .Take(ImmoSourceFields.MetroLimit)
            .ToArray();
    }

    private static Dictionary<string, (string Label, string Value)> Characteristics(JsonElement attributes)
    {
        var values = new Dictionary<string, (string Label, string Value)>(StringComparer.Ordinal);
        foreach (JsonElement attribute in SourceJson.Items(attributes))
        {
            if (SourceJson.Scalar(attribute, "slug") is { } slug && SourceJson.Scalar(attribute, "name") is { } label
                && ImmoSourceFields.ReadText(SourceJson.Scalar(attribute, "value"), ImmoSourceFields.AttributeValueLimit) is { } value)
                values.TryAdd(slug, (label, value));
        }

        return values;
    }

    private static string? Characteristic(Dictionary<string, (string Label, string Value)> characteristics, string slug)
    {
        return characteristics.TryGetValue(slug, out var characteristic)
            ? ImmoSourceFields.ReadText(characteristic.Value, ImmoSourceFields.LabelLimit) : null;
    }

    private static SortedDictionary<string, string> Attributes(
        Dictionary<string, (string Label, string Value)> characteristics,
        JsonElement node,
        HashSet<string> known)
    {
        var attributes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (label, value) in characteristics.Values)
            Add(attributes, label, value);

        if (node.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in node.EnumerateObject().Where(property => !known.Contains(property.Name)))
                Add(attributes, $"property.{property.Name}", SourceJson.Scalar(node, property.Name));
        }

        return attributes;
    }

    private static void Add(
        SortedDictionary<string, string> attributes,
        string name,
        string? value)
    {
        string key = name.Trim();
        string? text = ImmoSourceFields.ReadText(value, ImmoSourceFields.AttributeValueLimit);
        if (attributes.Count < ImmoSourceFields.AttributeLimit && text is not null
            && key is { Length: > 0 and <= ImmoSourceFields.AttributeNameLimit } && !key.Contains('\0'))
            attributes.TryAdd(key, text);
    }

    // A published zero is the site's "0 y.e." placeholder rather than a price, so it becomes null with a warning.
    private static decimal? Price(
        JsonElement node,
        string key,
        string field,
        List<string> warnings)
    {
        return NonZero(PositiveOrZero(SourceJson.Scalar(node, key)), field, warnings);
    }

    private static decimal? NonZero(
        decimal? value,
        string field,
        List<string> warnings)
    {
        if (value != 0m)
            return value;

        warnings.Add("price_zero_placeholder:" + field);
        return null;
    }

    private static decimal? PositiveOrZero(string? value)
    {
        string? digits = value?.Replace(" ", "", StringComparison.Ordinal).Replace("\u00A0", "", StringComparison.Ordinal)
            .Replace(',', '.');
        return decimal.TryParse(digits, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal number)
            ? number : null;
    }

    private static (string? Label, ImmoCurrencyType? Currency) Currency(JsonElement node)
    {
        string? label = Text(node, "currency", ImmoSourceFields.LabelLimit);
        ImmoCurrencyType? currency = SourceCurrencies.Read(label) == "USD" ? ImmoCurrencyType.Usd : null;
        return (label, currency);
    }

    private static string? CurrencyCode(ImmoCurrencyType? currency)
    {
        return currency switch { ImmoCurrencyType.Usd => "USD", _ => null };
    }

    private static bool HasPhone(JsonElement seller)
    {
        return SourceJson.Items(SourceJson.Property(seller, "phones")).Any(phone => SourceJson.Scalar(phone) is not null) || SourceJson.Scalar(seller, "phone") is not null;
    }

    private static bool? IsPresent(string? value)
    {
        return value?.ToLowerInvariant() switch
        {
            "есть" or "да" or "bor" or "ha" => true,
            "нет" or "yo'q" or "yoʻq" or "yo‘q" => false,
            _ => null,
        };
    }

    private static DateOnly? Date(string? value)
    {
        return DateOnly.TryParseExact(value, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date)
            ? date : null;
    }

    private static string? HtmlText(string? markup, int limit)
    {
        if (string.IsNullOrWhiteSpace(markup))
            return null;

        IDocument fragment = new HtmlParser().ParseDocument("<!DOCTYPE html><html><body>" + markup + "</body></html>");
        IElement? body = fragment.Body;
        if (body is null)
            return null;

        foreach (IElement lineBreak in body.QuerySelectorAll("br").ToArray())
            lineBreak.Replace(fragment.CreateTextNode("\n"));

        bool blocks = body.ChildNodes.All(node => node is IElement || string.IsNullOrWhiteSpace(node.TextContent));
        string text = blocks
            ? string.Join("\n\n", body.Children.Select(child => child.TextContent.Trim()).Where(part => part.Length > 0))
            : body.TextContent;
        return ImmoSourceFields.ReadText(text, limit);
    }

    private static JsonElement JsonLdOffer(IDocument html)
    {
        foreach (IElement script in html.QuerySelectorAll("script[type='application/ld+json']"))
        {
            JsonElement root = SourceJson.Parse(script.TextContent);
            JsonElement graph = SourceJson.Property(root, "@graph");
            IEnumerable<JsonElement> nodes = graph.ValueKind == JsonValueKind.Array ? graph.EnumerateArray()
                : root.ValueKind == JsonValueKind.Array ? root.EnumerateArray() : [root];
            foreach (JsonElement node in nodes)
            {
                JsonElement type = SourceJson.Property(node, "@type");
                bool product = SourceJson.Scalar(node, "@type") == "Product"
                    || type.ValueKind == JsonValueKind.Array && type.EnumerateArray().Any(item => SourceJson.Scalar(item) == "Product");
                JsonElement offers = SourceJson.Property(node, "offers");
                if (product && offers.ValueKind == JsonValueKind.Object)
                    return offers;
            }
        }

        return default;
    }

    private static IEnumerable<JsonElement> Entries(JsonElement state)
    {
        JsonElement data = SourceJson.Property(state, "data");
        return data.ValueKind == JsonValueKind.Object ? data.EnumerateObject().Select(property => property.Value) : [];
    }

    private static JsonElement ApiPage(
        JsonElement state,
        string apiPath,
        int page)
    {
        return Entries(state).FirstOrDefault(entry => ApiPath(entry) == apiPath
            && SourceJson.Scalar(SourceJson.Property(entry, "meta"), "current_page") == page.ToString(CultureInfo.InvariantCulture)
            && SourceJson.Property(entry, "data").ValueKind == JsonValueKind.Array);
    }

    private static string? ApiPath(JsonElement entry)
    {
        return Uri.TryCreate(SourceJson.Scalar(SourceJson.Property(entry, "meta"), "path"), UriKind.Absolute, out Uri? path) ? path.AbsolutePath : null;
    }

    private static bool HasNext(JsonElement result, int page)
    {
        return SourceJson.Scalar(SourceJson.Property(result, "links"), "next") is not null
            && SourceNumbers.WholeNumber(SourceJson.Scalar(SourceJson.Property(result, "meta"), "last_page")) is { } last && page < last;
    }

    private static string? FileUrl(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Uri.TryCreate(FilesRoot, path.Trim(), out Uri? url))
            return null;

        return url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.IdnHost == FilesHost && url.UserInfo.Length == 0
            && url.Query.Length == 0 && url.Fragment.Length == 0
            && url.AbsolutePath.StartsWith(FilesRoot.AbsolutePath, StringComparison.Ordinal)
            && url.AbsoluteUri.Length <= ImmoSourceFields.UrlLimit
                ? url.AbsoluteUri : null;
    }

    private static string ExternalKey(ImmoType kind, string id)
    {
        return (kind == ImmoType.Apartment ? "apartment:" : "complex:") + id;
    }

    private static string CatalogUrl(ImmoType kind, int page)
    {
        string first = kind == ImmoType.Apartment ? ImmoSourceAdapter.ApartmentCatalog : ImmoSourceAdapter.ComplexCatalog;
        return page > 1 ? first + "?page=" + page.ToString(CultureInfo.InvariantCulture) : first;
    }

    private static string ApartmentUrl(string slug, string id)
    {
        return ImmoSourceAdapter.ApartmentCatalog + "/" + Uri.EscapeDataString(slug) + "__" + id;
    }

    private static string ComplexUrl(string slug, string id)
    {
        return "https://" + ImmoSourceAdapter.Host + ComplexPathPrefix + Uri.EscapeDataString(slug) + "__" + id;
    }

    private static bool IsPublic(Uri url)
    {
        if (!url.IsAbsoluteUri || url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort
            || url.IdnHost != ImmoSourceAdapter.Host || url.UserInfo.Length != 0 || url.Fragment.Length != 0)
            return false;

        // The robots.txt rules that could match a reader address: /*.html$, /*location*, ?sortBy, ?scrollTo and ?deadline=.
        string address = url.PathAndQuery;
        return !address.Contains("location", StringComparison.OrdinalIgnoreCase)
            && !url.AbsolutePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase);
    }

    private static CatalogRef? CatalogPage(Uri url)
    {
        if (!IsPublic(url))
            return null;

        ImmoType? kind = url.AbsolutePath.TrimEnd('/') switch
        {
            ImmoSourceAdapter.ApartmentPath => ImmoType.Apartment,
            ImmoSourceAdapter.ComplexPath => ImmoType.Complex,
            _ => null,
        };

        if (kind is null)
            return null;
        if (url.Query.Length == 0)
            return new(kind.Value, 1);

        return url.Query.StartsWith("?page=", StringComparison.Ordinal)
            && int.TryParse(url.Query.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int page) && page > 0
                ? new(kind.Value, page) : null;
    }

    private static ComplexRef? ComplexPage(Uri url)
    {
        if (!IsPublic(url) || url.Query.Length != 0)
            return null;

        Match match = ComplexAddress().Match(url.AbsolutePath);
        return match.Success && NumericId(match.Groups["id"].Value) is { } id ? new(match.Groups["slug"].Value, id) : null;
    }

    private static string? NumericId(string? value)
    {
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long number) && number > 0
            ? number.ToString(CultureInfo.InvariantCulture) : null;
    }

    private static string? Text(
        JsonElement node,
        string key,
        int limit)
    {
        return ImmoSourceFields.ReadText(SourceJson.Scalar(node, key), limit);
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.Validation));
    }

    private static Result<CaptureReadResult> Refused(AppError error)
    {
        return Result<CaptureReadResult>.Fail(error);
    }

    [GeneratedRegex(@"^/novostroyki/zhk-(?<slug>[a-z0-9][a-z0-9-]*)__(?<id>[0-9]{1,18})$")]
    private static partial Regex ComplexAddress();

    [GeneratedRegex(@"^\s*(?<area>\d+(?:[.,]\d+)?)\s*(?:м²|m²|м2|m2)")]
    private static partial Regex AreaInTitle();

    [GeneratedRegex(@"(?<!\d)(?<rooms>\d+)\s*-\s*(?:комн|xonali)")]
    private static partial Regex RoomsInTitle();

    [GeneratedRegex(@",\s*(?:(?<floor>\d+)|\d+-\d+)/(?<floors>\d+)\s*$")]
    private static partial Regex FloorsInTitle();

    [GeneratedRegex(@"\d[\d\s\u00A0]*(?:[.,]\d+)?")]
    private static partial Regex Amounts();

    private readonly record struct CatalogRef(ImmoType Type, int Page);

    private readonly record struct ComplexRef(string Slug, string Id);
}
