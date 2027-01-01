using System.Globalization;
using System.Net;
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
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Reads Realting's Tashkent catalog cards and the facts each property page publishes.</summary>
/// <remarks>Rental pages carry no JSON-LD (seen 2026-11-27), so every field also has an on-page source.</remarks>
public sealed partial class RealtingCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "realting-html@1";
    private const string Site = "Realting";
    private const string RentalCategory = "long-term-rental";

    /// <inheritdoc />
    public string Key => "realting-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return CatalogPage(destination) is not null || Listing(destination) is not null;
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return document.StatusCode == 200
            && document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true && IsAllowed(document.FinalUrl);
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Refused(RealtingTexts.AddressRequired);

        ListingRef? listing = Listing(document.FinalUrl);

        if (listing != Listing(document.RequestUrl) || CatalogPage(document.RequestUrl) != CatalogPage(document.FinalUrl))
            return Refused(RealtingTexts.Redirected);

        IDocument html = await new HtmlParser().ParseDocumentAsync(Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running") is not null)
            return Refused(PageTexts.Challenged.ToError(AppErrorType.Validation, [("site", Site)]));

        return listing is null ? Discover(document.FinalUrl, html) : ReadListing(document, html, listing);
    }

    private static Result<CaptureReadResult> Discover(Uri page, IDocument html)
    {
        CatalogRef catalog = CatalogPage(page)!.Value;
        var discovered = new List<DiscoveredUrl>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (IElement card in html.QuerySelectorAll(".objects-list .teaser-tile"))
        {
            foreach (IElement anchor in card.QuerySelectorAll("a[href]"))
            {
                if (Resolve(page, anchor.GetAttribute("href")) is not { } url || Listing(url) is not { } listing
                    || listing.DealType != catalog.DealType || !seen.Add(listing.Id))
                    continue;

                discovered.Add(new()
                {
                    Url = url.AbsoluteUri, ExternalKey = listing.Id,
                    Title = RealtingSourceFields.ReadText(Collapse(card.QuerySelector(".teaser-title")?.TextContent), RealtingSourceFields.TitleLimit),
                });
            }
        }

        if (discovered.Count == 0)
            return Refused(RealtingTexts.CatalogWithoutCards);

        CatalogRef nextPage = catalog with { Page = catalog.Page + 1 };
        Uri? next = html.QuerySelectorAll("a[href]").Select(anchor => Resolve(page, anchor.GetAttribute("href")))
            .FirstOrDefault(url => url is not null && CatalogPage(url) == nextPage);
        if (next is not null)
            discovered.Add(new() { Url = next.AbsoluteUri, IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discovered });
    }

    private Result<CaptureReadResult> ReadListing(
        FetchedDocument document,
        IDocument html,
        ListingRef listing)
    {
        JsonElement[] nodes = html.QuerySelectorAll("script[type='application/ld+json']")
            .Select(script => SourceJson.Parse(script.TextContent)).SelectMany(Flatten).ToArray();
        Graph graph = ReadGraph(nodes);
        JsonElement item = ViewedItem(html, listing.Id);
        IElement? header = html.QuerySelector(".newb-top");
        string? declaredUrl = html.QuerySelector("meta[property='og:url']")?.GetAttribute("content");
        string? title = RealtingSourceFields.ReadText(Collapse(header?.QuerySelector("h1")?.TextContent) ?? SourceJson.TextOrNumber(graph.Property, "name"),
            RealtingSourceFields.TitleLimit);
        string[] category = SourceJson.TextOrNumber(item, "item_category")?.Split('/', 2) ?? [];

        if (html.QuerySelector(".newb-object[data-id]")?.GetAttribute("data-id") != listing.Id
            || declaredUrl is not null && (Resolve(document.FinalUrl, declaredUrl) is not { } declared || Listing(declared) != listing)
            || title is null || !IsDealMatch(listing.DealType, category.FirstOrDefault(), Breadcrumbs(document.FinalUrl, html, nodes)))
            return Refused(RealtingTexts.ListingUnidentified);

        var specs = new Dictionary<string, string>(StringComparer.Ordinal);
        var repeated = new List<KeyValuePair<string, string>>();
        var features = new List<string>();
        foreach (Spec spec in Specs(html.QuerySelector("#blockAddress")).Concat(Specs(html.QuerySelector("#blockParams"))))
        {
            if (spec.Value is null)
            {
                if (!features.Contains(spec.Label, StringComparer.Ordinal))
                    features.Add(spec.Label);
            }
            else if (!specs.TryAdd(spec.Label, spec.Value))
                repeated.Add(new($"{spec.Section}: {spec.Label}", spec.Value));
        }

        JsonElement address = SourceJson.Property(graph.Property, "address");
        string? locality = SourceJson.TextOrNumber(address, "addressLocality");
        string? addressLine = Collapse(header?.QuerySelector(".address")?.TextContent);
        string? city = Take(specs, "Город");

        if (!IsTashkent(city ?? locality ?? addressLine?.Split(',')[^1]))
            return Refused(RealtingTexts.ListingElsewhere);

        IElement[] headerPrices = header?.QuerySelectorAll(".price .price-item")
            .Where(element => element.Closest(".dropdown-menu") is null).ToArray() ?? [];
        IElement? price = headerPrices.FirstOrDefault(element => !IsPerMetre(element));
        IElement? perMetre = headerPrices.FirstOrDefault(IsPerMetre) ?? html.QuerySelectorAll("#blockParams .price-item").FirstOrDefault(IsPerMetre);
        IElement? microdata = html.QuerySelector("[itemprop='offers']");
        string? perMetreSpec = Take(specs, "Цена за м²");
        string? currency = new[]
            {
                SourceJson.TextOrNumber(graph.Offer, "priceCurrency"), microdata?.QuerySelector("meta[itemprop='priceCurrency']")?.GetAttribute("content"),
                SourceJson.TextOrNumber(item, "currency"),
            }
            .FirstOrDefault(code => code is { Length: 3 } && code.All(char.IsAsciiLetterUpper));
        (double? latitude, double? longitude) = Coordinates(html, graph.Property);
        (string? sellerType, string? sellerName, string? sellerUrl, string? sellerLanguages) = Seller(html, document.FinalUrl);
        string? countryCode = SourceJson.TextOrNumber(address, "addressCountry");
        string[] images = Images(html, graph.Property);

        var fields = new RealtingSourceFields
        {
            ExternalId = listing.Id,
            Url = document.FinalUrl.AbsoluteUri,
            Locale = RealtingSourceFields.ReadText(html.DocumentElement.GetAttribute("lang"), RealtingSourceFields.CodeLimit),
            DealType = listing.DealType,
            ListingCategory = RealtingSourceFields.ReadText(category.FirstOrDefault(), RealtingSourceFields.CodeLimit),
            PropertyKind = RealtingSourceFields.ReadText(category.Skip(1).FirstOrDefault(), RealtingSourceFields.CodeLimit),
            SchemaType = RealtingSourceFields.ReadText(Types(graph.Property).FirstOrDefault(), RealtingSourceFields.CodeLimit),
            Title = title,
            Description = RealtingSourceFields.ReadText(BlockText(html.QuerySelector("#blockDescription .description"))
                ?? MarkupText(SourceJson.TextOrNumber(graph.Property, "description")), RealtingSourceFields.DescriptionLimit),
            PriceText = RealtingSourceFields.ReadText(Collapse(price?.TextContent), RealtingSourceFields.PriceTextLimit),
            PriceAmount = PositiveDecimal(SourceJson.TextOrNumber(graph.Offer, "price"))
                ?? PositiveDecimal(microdata?.QuerySelector("meta[itemprop='price']")?.GetAttribute("content"))
                ?? PositiveDecimal(SourceJson.TextOrNumber(item, "price")),
            Currency = currency,
            PricePeriodText = RealtingSourceFields.ReadText(Collapse(header?.QuerySelector(".price span.fs-medium")?.TextContent),
                RealtingSourceFields.LabelLimit),
            PriceByCurrency = PriceByCurrency(price),
            PricePerSquareMetreText = RealtingSourceFields.ReadText(Collapse(perMetre?.TextContent) ?? perMetreSpec,
                RealtingSourceFields.PriceTextLimit),
            PricePerSquareMetreUsd = Money(perMetre?.GetAttribute("data-price-usd")),
            PriceHistory = PriceHistory(html),
            AreaSquareMetres = TakeArea(specs, "Общая площадь") ?? PositiveDecimal(SourceJson.TextOrNumber(SourceJson.Property(graph.Property, "floorSize"), "value")),
            LivingAreaSquareMetres = TakeArea(specs, "Жилая площадь"),
            RoomCount = TakeWhole(specs, "Количество комнат") ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "numberOfRooms")),
            BedroomCount = TakeWhole(specs, "Количество спален") ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "numberOfBedrooms")),
            BathroomCount = TakeWhole(specs, "Количество ванных") ?? TakeWhole(specs, "Количество ванных комнат")
                ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "numberOfFullBathrooms")) ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "numberOfBathroomsTotal")),
            Floor = TakeWhole(specs, "Этаж") ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "floorLevel")),
            BuildingFloors = TakeWhole(specs, "Количество этажей") is > 0 and var floors ? floors : null,
            YearBuilt = TakeWhole(specs, "Год постройки") ?? WholeNumber(SourceJson.TextOrNumber(graph.Property, "yearBuilt")),
            CountryCode = countryCode is { Length: 2 } && countryCode.All(char.IsAsciiLetterUpper) ? countryCode : null,
            Country = RealtingSourceFields.ReadText(Take(specs, "Страна"), RealtingSourceFields.LabelLimit),
            City = RealtingSourceFields.ReadText(city ?? locality, RealtingSourceFields.LabelLimit),
            District = RealtingSourceFields.ReadText(Take(specs, "Район") ?? SourceJson.TextOrNumber(address, "addressRegion"), RealtingSourceFields.LabelLimit),
            StreetAddress = RealtingSourceFields.ReadText(Take(specs, "Адрес") ?? SourceJson.TextOrNumber(address, "streetAddress"), RealtingSourceFields.LabelLimit),
            Metro = RealtingSourceFields.ReadText(Take(specs, "Метро"), RealtingSourceFields.LabelLimit),
            AddressLine = RealtingSourceFields.ReadText(addressLine, RealtingSourceFields.LabelLimit),
            Latitude = latitude,
            Longitude = longitude,
            LocationId = RealtingSourceFields.ReadText(SourceJson.TextOrNumber(item, "location_id"), RealtingSourceFields.CodeLimit),
            SellerType = RealtingSourceFields.ReadText(sellerType, RealtingSourceFields.LabelLimit),
            SellerName = RealtingSourceFields.ReadText(sellerName ?? SourceJson.TextOrNumber(graph.Agent, "name"), RealtingSourceFields.LabelLimit),
            SellerUrl = sellerUrl ?? SafeUrl(document.FinalUrl, SourceJson.TextOrNumber(graph.Agent, "url")),
            SellerLanguages = RealtingSourceFields.ReadText(sellerLanguages, RealtingSourceFields.LabelLimit),
            AgencyReference = RealtingSourceFields.ReadText(html.QuerySelectorAll(".newb-object-left div")
                .Where(element => element.ChildElementCount == 0).Select(element => CrmReference().Match(element.TextContent))
                .FirstOrDefault(match => match.Success)?.Groups["id"].Value, RealtingSourceFields.CodeLimit),
            PromotionLabel = RealtingSourceFields.ReadText(html.QuerySelector(".top-info .icon-priority[title]")?.GetAttribute("title"),
                RealtingSourceFields.LabelLimit),
            ImageUrls = images,
            Features = features.Select(feature => RealtingSourceFields.ReadText(feature, RealtingSourceFields.LabelLimit)!)
                .Take(RealtingSourceFields.FeatureLimit).ToArray(),
            Attributes = Attributes(specs.Concat(repeated)),
        };

        JsonElement sourceFields = fields.ToEnvelope(ParserVersion);
        JsonElement product = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product",
            ["name"] = fields.Title,
            ["description"] = fields.Description,
            ["url"] = fields.Url,
            ["image"] = fields.ImageUrls,
            ["offers"] = new Dictionary<string, object?>
            {
                ["price"] = fields.PriceAmount,
                ["priceCurrency"] = fields.Currency,
                ["businessFunction"] = fields.DealType == RealtingDealType.LongTermRent
                    ? "http://purl.org/goodrelations/v1#LeaseOut" : "http://purl.org/goodrelations/v1#Sell",
                ["seller"] = fields.SellerName is { } name ? new { name, url = fields.SellerUrl } : null,
            },
            ["location"] = new
            {
                address = new
                {
                    addressCountry = fields.CountryCode, addressLocality = fields.City, addressRegion = fields.District,
                    streetAddress = fields.StreetAddress,
                },
                geo = fields.Latitude is { } lat && fields.Longitude is { } lng ? new { latitude = lat, longitude = lng } : null,
            },
        });
        var capture = new Capture
        {
            ExternalKey = listing.Id,
            Url = fields.Url,
            OriginKey = $"{RealtingSourceAdapter.Host}:property:{listing.Id}",
            RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri,
            HttpStatus = document.StatusCode,
            CapturedAtUtc = document.FetchedAtUtc,
            ContentType = document.ContentType,
            Body = document.Body,
            Locale = fields.Locale,
            ContentProjection = sourceFields.GetRawText(),
            Structured = [product, JsonSerializer.SerializeToElement(new { reader = "page", source = Key, sourceFields })],
            Media = images.Select((image, index) => new CaptureMedia { Url = image, Type = MediaType.Image, Position = index }).ToArray(),
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture] });
    }

    private static Graph ReadGraph(JsonElement[] nodes)
    {
        ILookup<string, JsonElement> byId = nodes.Where(node => SourceJson.TextOrNumber(node, "@id") is not null)
            .ToLookup(node => SourceJson.TextOrNumber(node, "@id")!, StringComparer.Ordinal);
        JsonElement listing = nodes.FirstOrDefault(node => IsType(node, "RealEstateListing"));
        string? id = SourceJson.TextOrNumber(listing, "@id");
        IEnumerable<JsonElement> sameId = id is null ? [] : byId[id];
        JsonElement property = Reference(byId, SourceJson.Property(listing, "about"));
        if (!IsTyped(property))
            property = sameId.FirstOrDefault(node => !IsType(node, "RealEstateListing") && !IsType(node, "Product") && IsTyped(node));
        JsonElement product = sameId.FirstOrDefault(node => IsType(node, "Product"));
        JsonElement offer = new[] { listing, product, property }
            .Select(node => Reference(byId, SourceJson.Property(node, "offers"))).FirstOrDefault(IsTyped);
        return new(property, offer, Reference(byId, SourceJson.Property(offer, "offeredBy")));
    }

    private static JsonElement Reference(ILookup<string, JsonElement> byId, JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
            node = node.EnumerateArray().FirstOrDefault();
        if (node.ValueKind != JsonValueKind.Object)
            return default;

        return !IsTyped(node) && SourceJson.TextOrNumber(node, "@id") is { } id && byId[id].FirstOrDefault(IsTyped) is { ValueKind: JsonValueKind.Object } target
            ? target : node;
    }

    private static JsonElement ViewedItem(IDocument html, string id)
    {
        foreach (IElement script in html.QuerySelectorAll("script:not([src])"))
        {
            string text = script.TextContent;
            int start = text.IndexOf("\"view_item\"", StringComparison.Ordinal);
            int items = start < 0 ? -1 : text.IndexOf("\"items\"", start, StringComparison.Ordinal);
            int open = items < 0 ? -1 : text.IndexOf('{', items);

            if (open < 0)
                continue;

            int close = open;
            for (int attempt = 0; attempt < 8 && (close = text.IndexOf('}', close + 1)) > 0; attempt++)
            {
                JsonElement item = SourceJson.Parse(text[open..(close + 1)]);
                if (item.ValueKind == JsonValueKind.Object)
                    return SourceJson.TextOrNumber(item, "item_id") == id ? item : default;
            }
        }

        return default;
    }

    private static bool IsDealMatch(
        RealtingDealType deal,
        string? category,
        IReadOnlyList<string> crumbs)
    {
        bool rental = deal == RealtingDealType.LongTermRent;
        bool? byCategory = category is null ? null
            : rental ? category == RentalCategory : !category.Contains("rent", StringComparison.OrdinalIgnoreCase);
        bool? byCrumbs = crumbs.Count == 0 ? null
            : rental ? crumbs.Any(IsRentalPath) : !crumbs.Any(path => IsRentalPath(path) || path.StartsWith("/short-term-rental", StringComparison.Ordinal));
        return (byCategory ?? byCrumbs) == true && byCategory != false && byCrumbs != false;
    }

    private static bool IsRentalPath(string path)
    {
        return path.StartsWith("/property-to-rent", StringComparison.Ordinal);
    }

    private static List<string> Breadcrumbs(
        Uri page,
        IDocument html,
        IEnumerable<JsonElement> nodes)
    {
        return nodes.Where(node => IsType(node, "BreadcrumbList"))
            .SelectMany(node => SourceJson.Items(SourceJson.Property(node, "itemListElement")))
            .Select(entry => SourceJson.Property(entry, "item") is { ValueKind: JsonValueKind.Object } target ? SourceJson.TextOrNumber(target, "@id") : SourceJson.TextOrNumber(entry, "item"))
            .Concat(html.QuerySelectorAll("ol.navigation a[href]").Select(anchor => anchor.GetAttribute("href")))
            .Select(href => Resolve(page, href)?.AbsolutePath).OfType<string>().ToList();
    }

    private static bool IsTashkent(string? city)
    {
        return city?.Trim() is { } name
            && (name.Equals("Ташкент", StringComparison.OrdinalIgnoreCase) || name.Equals("Tashkent", StringComparison.OrdinalIgnoreCase)
                || name.Equals("Toshkent", StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<Spec> Specs(IElement? block)
    {
        if (block is null)
            yield break;

        string blockTitle = Collapse(block.QuerySelector("h2")?.TextContent) ?? "";
        foreach (IElement entry in block.QuerySelectorAll("li"))
        {
            string section = Collapse(entry.Closest(".tags-block")?.QuerySelector("h3.tags-block-title")?.TextContent) ?? blockTitle;
            IElement? pair = entry.QuerySelector(".lh-small");
            IElement[] parts = pair?.Children.ToArray() ?? [];
            string? label = pair is null ? Collapse(entry.TextContent) : parts.Length > 0 ? Collapse(parts[0].TextContent) : null;
            string? value = parts.Length > 1 ? Collapse(string.Join(" ", parts.Skip(1).Select(part => part.TextContent))) : null;
            if (label is not null)
                yield return new(section, label, value);
        }
    }

    private static string? Take(Dictionary<string, string> specs, string label)
    {
        return specs.Remove(label, out string? value) ? value : null;
    }

    private static int? TakeWhole(Dictionary<string, string> specs, string label)
    {
        return specs.TryGetValue(label, out string? text) && WholeNumber(text) is { } number && specs.Remove(label) ? number : null;
    }

    private static decimal? TakeArea(Dictionary<string, string> specs, string label)
    {
        return specs.TryGetValue(label, out string? text) && AreaValue().Match(text) is { Success: true } match
            && PositiveDecimal(Spaces().Replace(match.Groups["number"].Value, "") + match.Groups["fraction"].Value) is { } area
            && specs.Remove(label) ? area : null;
    }

    private static SortedDictionary<string, string> Attributes(IEnumerable<KeyValuePair<string, string>> pairs)
    {
        var attributes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, raw) in pairs)
        {
            if (attributes.Count == RealtingSourceFields.AttributeLimit)
                break;

            if (key.Length <= RealtingSourceFields.AttributeNameLimit && !key.Contains('\0')
                && RealtingSourceFields.ReadText(raw, RealtingSourceFields.AttributeValueLimit) is { } value)
                attributes.TryAdd(key, value);
        }

        return attributes;
    }

    private static bool IsPerMetre(IElement element)
    {
        return Collapse(element.TextContent)?.Contains("/м²", StringComparison.Ordinal) == true;
    }

    private static SortedDictionary<string, string> PriceByCurrency(IElement? price)
    {
        var values = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (IAttr attribute in price?.Attributes ?? Enumerable.Empty<IAttr>())
        {
            if (!attribute.Name.StartsWith("data-price-", StringComparison.Ordinal) || values.Count == RealtingSourceFields.CurrencyLimit)
                continue;

            string code = attribute.Name["data-price-".Length..].ToUpperInvariant();
            if (code.Length == 3 && code.All(char.IsAsciiLetterUpper)
                && RealtingSourceFields.ReadText(Collapse(attribute.Value), RealtingSourceFields.PriceTextLimit) is { } text)
                values.TryAdd(code, text);
        }

        return values;
    }

    private static RealtingPricePoint[] PriceHistory(IDocument html)
    {
        return html.QuerySelectorAll("[aria-labelledby='priceHistory'] > div")
            .Select(row =>
            {
                string? date = Collapse(row.QuerySelector(".color-dark")?.TextContent);
                IElement? price = row.QuerySelector(".price-item");
                return new RealtingPricePoint
                {
                    Date = DateOnly.TryParseExact(date, "dd.MM.yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
                        ? day : null,
                    DateText = RealtingSourceFields.ReadText(date, RealtingSourceFields.CodeLimit),
                    PriceText = RealtingSourceFields.ReadText(Collapse(price?.TextContent), RealtingSourceFields.PriceTextLimit),
                    AmountUsd = Money(price?.GetAttribute("data-price-usd")),
                    PriceByCurrency = PriceByCurrency(price),
                };
            })
            .Where(point => point.DateText is not null || point.PriceText is not null)
            .Take(RealtingSourceFields.PriceHistoryLimit).ToArray();
    }

    private static string[] Images(IDocument html, JsonElement property)
    {
        string?[] sources = html.QuerySelectorAll("#newbGallery [data-src]").Select(item => item.GetAttribute("data-src")).ToArray();
        if (sources.Length == 0)
            sources = html.QuerySelectorAll(".newb-gallery meta[itemprop='contentUrl']").Select(item => item.GetAttribute("content")).ToArray();
        if (sources.Length == 0)
            sources = SourceJson.Property(property, "image") is { ValueKind: JsonValueKind.Array } list
                ? list.EnumerateArray().Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString() : null).ToArray()
                : [SourceJson.TextOrNumber(property, "image")];

        return sources.Select(Image).OfType<string>().Distinct(StringComparer.Ordinal).Take(RealtingSourceFields.ImageLimit).ToArray();
    }

    private static string? Image(string? value)
    {
        return value is { Length: > 0 and <= RealtingSourceFields.UrlLimit } && Uri.TryCreate(value, UriKind.Absolute, out var url)
            && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0
            && (url.IdnHost == RealtingSourceAdapter.Host
                || url.IdnHost.EndsWith(".realting.com", StringComparison.Ordinal)
                || url.IdnHost.EndsWith(".realting.uz", StringComparison.Ordinal))
                ? url.AbsoluteUri : null;
    }

    private static (string? Type, string? Name, string? Url, string? Languages) Seller(IDocument html, Uri page)
    {
        string? type = null, name = null, url = null, languages = null;
        IElement? contacts = html.QuerySelector(".newb-object-right .contacts");
        foreach (IElement info in contacts?.QuerySelectorAll(".company-info") ?? Enumerable.Empty<IElement>())
        {
            string? label = Collapse(info.QuerySelector(".company-info-desc > .color-dark")?.TextContent);
            IElement? title = info.QuerySelector(".company-title");
            string? value = Collapse(title?.TextContent);

            if (label is null || value is null)
                continue;
            if (label == "Языки общения")
                languages ??= value;
            else if (type is null)
            {
                (type, name) = (label, value);
                url = SafeUrl(page, (title!.Closest("a[href]") ?? info.Closest("a[href]"))?.GetAttribute("href"));
            }
        }

        return (type, name, url, languages);
    }

    private static (double? Latitude, double? Longitude) Coordinates(IDocument html, JsonElement property)
    {
        JsonElement geo = SourceJson.Property(property, "geo");
        double? latitude = Coordinate(SourceJson.TextOrNumber(property, "latitude") ?? SourceJson.TextOrNumber(geo, "latitude"), 90);
        double? longitude = Coordinate(SourceJson.TextOrNumber(property, "longitude") ?? SourceJson.TextOrNumber(geo, "longitude"), 180);

        if (latitude is not null && longitude is not null)
            return (latitude, longitude);

        foreach (IElement script in html.QuerySelectorAll("script:not([src])"))
        {
            if (MapMarker().Match(script.TextContent) is { Success: true } marker
                && Coordinate(marker.Groups["lat"].Value, 90) is { } lat && Coordinate(marker.Groups["lng"].Value, 180) is { } lng)
                return (lat, lng);
        }

        return (null, null);
    }

    private static double? Coordinate(string? text, double limit)
    {
        return double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
            && value != 0 && Math.Abs(value) <= limit ? value : null;
    }

    private static string? BlockText(IElement? element)
    {
        if (element is null)
            return null;

        var text = new StringBuilder();
        bool pendingBreak = true;
        AppendText(element, text, ref pendingBreak);
        return Paragraphs(text.ToString());
    }

    private static void AppendText(
        INode node,
        StringBuilder text,
        ref bool pendingBreak)
    {
        foreach (INode child in node.ChildNodes)
        {
            switch (child)
            {
                case IText fragment:
                    string data = fragment.Data.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
                    int newline = data.IndexOf('\n');
                    if (pendingBreak && newline >= 0 && string.IsNullOrWhiteSpace(data[..newline]))
                        data = data[(newline + 1)..];
                    text.Append(data);
                    pendingBreak &= string.IsNullOrWhiteSpace(data);
                    break;
                case IElement { LocalName: "br" }:
                    text.Append('\n');
                    pendingBreak = true;
                    break;
                case IElement { LocalName: "script" or "style" or "template" }:
                    break;
                case IElement element:
                    bool block = element.LocalName is "p" or "div" or "li" or "ul" or "ol" or "section" or "blockquote" or "tr"
                        or "h1" or "h2" or "h3" or "h4" or "h5" or "h6";
                    if (block)
                    {
                        text.Append('\n');
                        pendingBreak = true;
                    }
                    AppendText(element, text, ref pendingBreak);
                    if (block)
                    {
                        text.Append('\n');
                        pendingBreak = true;
                    }
                    break;
            }
        }
    }

    private static string? MarkupText(string? markup)
    {
        return markup is null ? null
            : Paragraphs(WebUtility.HtmlDecode(Tags().Replace(LineBreak().Replace(markup.Replace("\r\n", "\n", StringComparison.Ordinal), "\n"), "")));
    }

    private static string? Paragraphs(string text)
    {
        var result = new StringBuilder();
        bool blank = false;
        foreach (string raw in text.Split('\n'))
        {
            string line = Spaces().Replace(raw, " ").Trim();
            if (line.Length == 0)
            {
                blank = result.Length > 0;
                continue;
            }

            if (result.Length > 0)
                result.Append(blank ? "\n\n" : "\n");
            result.Append(line);
            blank = false;
        }

        return result.Length == 0 ? null : result.ToString();
    }

    private static string? Collapse(string? text)
    {
        return text is null ? null : Spaces().Replace(text, " ").Trim() is { Length: > 0 } value ? value : null;
    }

    private static decimal? PositiveDecimal(string? text)
    {
        return SourceNumbers.PositiveDecimal(text) / 1.000000000000000000000000000000000m;
    }

    private static decimal? Money(string? text)
    {
        return text is not null && MoneyValue().Match(text) is { Success: true } match
            ? PositiveDecimal(Spaces().Replace(match.Value, "")) : null;
    }

    private static int? WholeNumber(string? text)
    {
        return SourceNumbers.WholeNumber(Spaces().Replace(text ?? "", ""));
    }

    private static string? SafeUrl(Uri page, string? href)
    {
        return href is { Length: > 0 and <= RealtingSourceFields.UrlLimit } && Uri.TryCreate(page, href, out var url)
            && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0
                ? url.AbsoluteUri
                : null;
    }

    private static Uri? Resolve(Uri page, string? href)
    {
        return !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(page, href, out var url) && IsPublic(url) ? url : null;
    }

    private static bool IsPublic(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort
            && url.IdnHost == RealtingSourceAdapter.Host && url.UserInfo.Length == 0 && url.Fragment.Length == 0
            && url.AbsoluteUri.Length <= RealtingSourceFields.UrlLimit;
    }

    private static CatalogRef? CatalogPage(Uri url)
    {
        RealtingDealType? deal = !IsPublic(url) ? null : url.AbsolutePath switch
        {
            RealtingSourceAdapter.SalePath => RealtingDealType.Sale,
            RealtingSourceAdapter.RentPath => RealtingDealType.LongTermRent,
            _ => null,
        };

        if (deal is null)
            return null;
        if (url.Query.Length == 0)
            return new(deal.Value, 1);

        return url.Query.StartsWith("?page=", StringComparison.Ordinal)
            && int.TryParse(url.Query.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out int page) && page > 0
            ? new(deal.Value, page) : null;
    }

    private static ListingRef? Listing(Uri url)
    {
        if (!IsPublic(url) || url.Query.Length != 0 || url.Segments.Length != 3)
            return null;

        RealtingDealType? deal = url.Segments[1] switch
        {
            "property/" => RealtingDealType.Sale,
            "property-to-rent/" => RealtingDealType.LongTermRent,
            _ => null,
        };
        string id = url.Segments[2];
        return deal is not null && id.Length is > 0 and <= 18 && id[0] != '0' && id.All(char.IsAsciiDigit) ? new(id, deal.Value) : null;
    }

    private static IEnumerable<JsonElement> Flatten(JsonElement node)
    {
        return node.ValueKind switch
        {
            JsonValueKind.Array => node.EnumerateArray().SelectMany(Flatten),
            JsonValueKind.Object when SourceJson.Property(node, "@graph") is { ValueKind: JsonValueKind.Array } graph => graph.EnumerateArray().SelectMany(Flatten),
            JsonValueKind.Object => new[] { node },
            _ => Array.Empty<JsonElement>(),
        };
    }

    private static IEnumerable<string> Types(JsonElement node)
    {
        return SourceJson.Property(node, "@type") switch
        {
            { ValueKind: JsonValueKind.String } type => [type.GetString()!],
            { ValueKind: JsonValueKind.Array } types => types.EnumerateArray()
                .Where(type => type.ValueKind == JsonValueKind.String).Select(type => type.GetString()!),
            _ => [],
        };
    }

    private static bool IsType(JsonElement node, string type)
    {
        return Types(node).Contains(type, StringComparer.Ordinal);
    }

    private static bool IsTyped(JsonElement node)
    {
        return Types(node).Any();
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.Validation));
    }

    private static Result<CaptureReadResult> Refused(AppError error)
    {
        return Result<CaptureReadResult>.Fail(error);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?<number>[0-9]{1,3}(?:\s[0-9]{3})+|[0-9]+)(?<fraction>[.,][0-9]+)?\s*(?:м²|м2|m²|m2|кв\.?\s*м\.?)?$",
        RegexOptions.CultureInvariant)]
    private static partial Regex AreaValue();

    [GeneratedRegex(@"[0-9](?:[0-9]|\s(?=[0-9]))*(?:[.,][0-9]{1,2})?", RegexOptions.CultureInvariant)]
    private static partial Regex MoneyValue();

    [GeneratedRegex(@"singleMarker\(\s*\[\s*'(?<lng>-?[0-9]+(?:\.[0-9]+)?)'\s*,\s*'(?<lat>-?[0-9]+(?:\.[0-9]+)?)'\s*\]", RegexOptions.CultureInvariant)]
    private static partial Regex MapMarker();

    [GeneratedRegex(@"^\s*In CRM:\s*(?<id>\S+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex CrmReference();

    [GeneratedRegex(@"<br\s*/?>\n?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LineBreak();

    [GeneratedRegex(@"<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();

    private readonly record struct CatalogRef(RealtingDealType DealType, int Page);

    private sealed record ListingRef(string Id, RealtingDealType DealType);

    private sealed record Spec(
        string Section,
        string Label,
        string? Value);

    private readonly record struct Graph(
        JsonElement Property,
        JsonElement Offer,
        JsonElement Agent);
}
