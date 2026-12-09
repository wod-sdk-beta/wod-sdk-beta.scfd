using System.Globalization;
using System.Net;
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

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Realting;

/// <summary>Reads Realting's Tashkent catalog cards and the facts each property page publishes.</summary>
/// <remarks>Sale pages carry a JSON-LD graph (<c>RealEstateListing</c>, the property node, <c>Offer</c>, the agent); rental
/// pages observed on 2026-11-27 carried none, so every field also has its on-page source: the header, the location and
/// parameter blocks, the gallery, the publisher card, the price history and the page's view-item data.</remarks>
public sealed partial class RealtingCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "realting-html@1";
    private const string RentalCategory = "long-term-rental";

    /// <inheritdoc />
    public string Key => "realting-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination) => CatalogPage(destination) is not null || Listing(destination) is not null;

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document) => document.StatusCode == 200
        && document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) == true && IsAllowed(document.FinalUrl);

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Invalid("Use a public Realting Tashkent catalog page or a property page.");

        ListingRef? listing = Listing(document.FinalUrl);

        if (listing != Listing(document.RequestUrl) || CatalogPage(document.RequestUrl) != CatalogPage(document.FinalUrl))
            return Invalid("Realting redirected to another property or catalog page.");

        IDocument html = await new HtmlParser().ParseDocumentAsync(Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (html.QuerySelector("#challenge-form, #cf-challenge-running") is not null)
            return Invalid("Realting returned an access challenge.");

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
            return Invalid("The Realting catalog response contains no identifiable property cards.");

        CatalogRef nextPage = catalog with { Page = catalog.Page + 1 };
        Uri? next = html.QuerySelectorAll("a[href]").Select(anchor => Resolve(page, anchor.GetAttribute("href")))
            .FirstOrDefault(url => url is not null && CatalogPage(url) == nextPage);
        if (next is not null)
            discovered.Add(new() { Url = next.AbsoluteUri, IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = discovered });
    }

    private Result<CaptureReadResult> ReadListing(FetchedDocument document, IDocument html, ListingRef listing)
    {
        JsonElement[] nodes = html.QuerySelectorAll("script[type='application/ld+json']")
            .Select(script => Parse(script.TextContent)).SelectMany(Flatten).ToArray();
        Graph graph = ReadGraph(nodes);
        JsonElement item = ViewedItem(html, listing.Id);
        IElement? header = html.QuerySelector(".newb-top");
        string? declaredUrl = html.QuerySelector("meta[property='og:url']")?.GetAttribute("content");
        string? title = RealtingSourceFields.ReadText(Collapse(header?.QuerySelector("h1")?.TextContent) ?? Scalar(graph.Property, "name"),
            RealtingSourceFields.TitleLimit);
        string[] category = Scalar(item, "item_category")?.Split('/', 2) ?? [];

        if (html.QuerySelector(".newb-object[data-id]")?.GetAttribute("data-id") != listing.Id
            || declaredUrl is not null && (Resolve(document.FinalUrl, declaredUrl) is not { } declared || Listing(declared) != listing)
            || title is null || !IsDealMatch(listing.DealType, category.FirstOrDefault(), Breadcrumbs(document.FinalUrl, html, nodes)))
            return Invalid("The page did not identify the requested Realting property listing.");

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

        JsonElement address = Property(graph.Property, "address");
        string? locality = Scalar(address, "addressLocality");
        string? addressLine = Collapse(header?.QuerySelector(".address")?.TextContent);
        string? city = Take(specs, "Город");

        if (!IsTashkent(city ?? locality ?? addressLine?.Split(',')[^1]))
            return Invalid("The listing is not in the city of Tashkent.");

        IElement[] headerPrices = header?.QuerySelectorAll(".price .price-item")
            .Where(element => element.Closest(".dropdown-menu") is null).ToArray() ?? [];
        IElement? price = headerPrices.FirstOrDefault(element => !IsPerMetre(element));
        IElement? perMetre = headerPrices.FirstOrDefault(IsPerMetre) ?? html.QuerySelectorAll("#blockParams .price-item").FirstOrDefault(IsPerMetre);
        IElement? microdata = html.QuerySelector("[itemprop='offers']");
        string? perMetreSpec = Take(specs, "Цена за м²");
        string? currency = new[]
            {
                Scalar(graph.Offer, "priceCurrency"), microdata?.QuerySelector("meta[itemprop='priceCurrency']")?.GetAttribute("content"),
                Scalar(item, "currency"),
            }
            .FirstOrDefault(code => code is { Length: 3 } && code.All(char.IsAsciiLetterUpper));
        (double? latitude, double? longitude) = Coordinates(html, graph.Property);
        (string? sellerType, string? sellerName, string? sellerUrl, string? sellerLanguages) = Seller(html, document.FinalUrl);
        string? countryCode = Scalar(address, "addressCountry");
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
                ?? MarkupText(Scalar(graph.Property, "description")), RealtingSourceFields.DescriptionLimit),
            PriceText = RealtingSourceFields.ReadText(Collapse(price?.TextContent), RealtingSourceFields.PriceTextLimit),
            PriceAmount = PositiveDecimal(Scalar(graph.Offer, "price"))
                ?? PositiveDecimal(microdata?.QuerySelector("meta[itemprop='price']")?.GetAttribute("content"))
                ?? PositiveDecimal(Scalar(item, "price")),
            Currency = currency,
            PricePeriodText = RealtingSourceFields.ReadText(Collapse(header?.QuerySelector(".price span.fs-medium")?.TextContent),
                RealtingSourceFields.LabelLimit),
            PriceByCurrency = PriceByCurrency(price),
            PricePerSquareMetreText = RealtingSourceFields.ReadText(Collapse(perMetre?.TextContent) ?? perMetreSpec,
                RealtingSourceFields.PriceTextLimit),
            PricePerSquareMetreUsd = Money(perMetre?.GetAttribute("data-price-usd")),
            PriceHistory = PriceHistory(html),
            AreaSquareMetres = TakeArea(specs, "Общая площадь") ?? PositiveDecimal(Scalar(Property(graph.Property, "floorSize"), "value")),
            LivingAreaSquareMetres = TakeArea(specs, "Жилая площадь"),
            RoomCount = TakeWhole(specs, "Количество комнат") ?? WholeNumber(Scalar(graph.Property, "numberOfRooms")),
            BedroomCount = TakeWhole(specs, "Количество спален") ?? WholeNumber(Scalar(graph.Property, "numberOfBedrooms")),
            BathroomCount = TakeWhole(specs, "Количество ванных") ?? TakeWhole(specs, "Количество ванных комнат")
                ?? WholeNumber(Scalar(graph.Property, "numberOfFullBathrooms")) ?? WholeNumber(Scalar(graph.Property, "numberOfBathroomsTotal")),
            Floor = TakeWhole(specs, "Этаж") ?? WholeNumber(Scalar(graph.Property, "floorLevel")),
            BuildingFloors = TakeWhole(specs, "Количество этажей") is > 0 and var floors ? floors : null,
            YearBuilt = TakeWhole(specs, "Год постройки") ?? WholeNumber(Scalar(graph.Property, "yearBuilt")),
            CountryCode = countryCode is { Length: 2 } && countryCode.All(char.IsAsciiLetterUpper) ? countryCode : null,
            Country = RealtingSourceFields.ReadText(Take(specs, "Страна"), RealtingSourceFields.LabelLimit),
            City = RealtingSourceFields.ReadText(city ?? locality, RealtingSourceFields.LabelLimit),
            District = RealtingSourceFields.ReadText(Take(specs, "Район") ?? Scalar(address, "addressRegion"), RealtingSourceFields.LabelLimit),
            StreetAddress = RealtingSourceFields.ReadText(Take(specs, "Адрес") ?? Scalar(address, "streetAddress"), RealtingSourceFields.LabelLimit),
            Metro = RealtingSourceFields.ReadText(Take(specs, "Метро"), RealtingSourceFields.LabelLimit),
            AddressLine = RealtingSourceFields.ReadText(addressLine, RealtingSourceFields.LabelLimit),
            Latitude = latitude,
            Longitude = longitude,
            LocationId = RealtingSourceFields.ReadText(Scalar(item, "location_id"), RealtingSourceFields.CodeLimit),
            SellerType = RealtingSourceFields.ReadText(sellerType, RealtingSourceFields.LabelLimit),
            SellerName = RealtingSourceFields.ReadText(sellerName ?? Scalar(graph.Agent, "name"), RealtingSourceFields.LabelLimit),
            SellerUrl = sellerUrl ?? SafeUrl(document.FinalUrl, Scalar(graph.Agent, "url")),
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
        ILookup<string, JsonElement> byId = nodes.Where(node => Scalar(node, "@id") is not null)
            .ToLookup(node => Scalar(node, "@id")!, StringComparer.Ordinal);
        JsonElement listing = nodes.FirstOrDefault(node => IsType(node, "RealEstateListing"));
        string? id = Scalar(listing, "@id");
        IEnumerable<JsonElement> sameId = id is null ? [] : byId[id];
        JsonElement property = Reference(byId, Property(listing, "about"));
        if (!IsTyped(property))
            property = sameId.FirstOrDefault(node => !IsType(node, "RealEstateListing") && !IsType(node, "Product") && IsTyped(node));
        JsonElement product = sameId.FirstOrDefault(node => IsType(node, "Product"));
        JsonElement offer = new[] { listing, product, property }
            .Select(node => Reference(byId, Property(node, "offers"))).FirstOrDefault(IsTyped);
        return new(property, offer, Reference(byId, Property(offer, "offeredBy")));
    }

    private static JsonElement Reference(ILookup<string, JsonElement> byId, JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
            node = node.EnumerateArray().FirstOrDefault();
        if (node.ValueKind != JsonValueKind.Object)
            return default;

        return !IsTyped(node) && Scalar(node, "@id") is { } id && byId[id].FirstOrDefault(IsTyped) is { ValueKind: JsonValueKind.Object } target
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
                JsonElement item = Parse(text[open..(close + 1)]);
                if (item.ValueKind == JsonValueKind.Object)
                    return Scalar(item, "item_id") == id ? item : default;
            }
        }

        return default;
    }

    private static bool IsDealMatch(RealtingDealType deal, string? category, IReadOnlyList<string> crumbs)
    {
        bool rental = deal == RealtingDealType.LongTermRent;
        bool? byCategory = category is null ? null
            : rental ? category == RentalCategory : !category.Contains("rent", StringComparison.OrdinalIgnoreCase);
        bool? byCrumbs = crumbs.Count == 0 ? null
            : rental ? crumbs.Any(IsRentalPath) : !crumbs.Any(path => IsRentalPath(path) || path.StartsWith("/short-term-rental", StringComparison.Ordinal));
        return (byCategory ?? byCrumbs) == true && byCategory != false && byCrumbs != false;
    }

    private static bool IsRentalPath(string path) => path.StartsWith("/property-to-rent", StringComparison.Ordinal);

    private static List<string> Breadcrumbs(Uri page, IDocument html, IEnumerable<JsonElement> nodes) =>
        nodes.Where(node => IsType(node, "BreadcrumbList"))
            .SelectMany(node => Items(Property(node, "itemListElement")))
            .Select(entry => Property(entry, "item") is { ValueKind: JsonValueKind.Object } target ? Scalar(target, "@id") : Scalar(entry, "item"))
            .Concat(html.QuerySelectorAll("ol.navigation a[href]").Select(anchor => anchor.GetAttribute("href")))
            .Select(href => Resolve(page, href)?.AbsolutePath).OfType<string>().ToList();

    private static bool IsTashkent(string? city) => city?.Trim() is { } name
        && (name.Equals("Ташкент", StringComparison.OrdinalIgnoreCase) || name.Equals("Tashkent", StringComparison.OrdinalIgnoreCase)
            || name.Equals("Toshkent", StringComparison.OrdinalIgnoreCase));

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

    private static string? Take(Dictionary<string, string> specs, string label) =>
        specs.Remove(label, out string? value) ? value : null;

    private static int? TakeWhole(Dictionary<string, string> specs, string label) =>
        specs.TryGetValue(label, out string? text) && WholeNumber(text) is { } number && specs.Remove(label) ? number : null;

    private static decimal? TakeArea(Dictionary<string, string> specs, string label) =>
        specs.TryGetValue(label, out string? text) && AreaValue().Match(text) is { Success: true } match
        && PositiveDecimal(Spaces().Replace(match.Groups["number"].Value, "") + match.Groups["fraction"].Value) is { } area
        && specs.Remove(label) ? area : null;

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

    private static bool IsPerMetre(IElement element) => Collapse(element.TextContent)?.Contains("/м²", StringComparison.Ordinal) == true;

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

    private static RealtingPricePoint[] PriceHistory(IDocument html) => html.QuerySelectorAll("[aria-labelledby='priceHistory'] > div")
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

    private static string[] Images(IDocument html, JsonElement property)
    {
        string?[] sources = html.QuerySelectorAll("#newbGallery [data-src]").Select(item => item.GetAttribute("data-src")).ToArray();
        if (sources.Length == 0)
            sources = html.QuerySelectorAll(".newb-gallery meta[itemprop='contentUrl']").Select(item => item.GetAttribute("content")).ToArray();
        if (sources.Length == 0)
            sources = Property(property, "image") is { ValueKind: JsonValueKind.Array } list
                ? list.EnumerateArray().Select(entry => entry.ValueKind == JsonValueKind.String ? entry.GetString() : null).ToArray()
                : [Scalar(property, "image")];

        return sources.Select(Image).OfType<string>().Distinct(StringComparer.Ordinal).Take(RealtingSourceFields.ImageLimit).ToArray();
    }

    private static string? Image(string? value) =>
        value is { Length: > 0 and <= RealtingSourceFields.UrlLimit } && Uri.TryCreate(value, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0
        && (url.IdnHost == RealtingSourceAdapter.Host || url.IdnHost.EndsWith(".realting.com", StringComparison.Ordinal)
            || url.IdnHost.EndsWith(".realting.uz", StringComparison.Ordinal))
            ? url.AbsoluteUri : null;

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
        JsonElement geo = Property(property, "geo");
        double? latitude = Coordinate(Scalar(property, "latitude") ?? Scalar(geo, "latitude"), 90);
        double? longitude = Coordinate(Scalar(property, "longitude") ?? Scalar(geo, "longitude"), 180);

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

    private static double? Coordinate(string? text, double limit) =>
        double.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
        && value != 0 && Math.Abs(value) <= limit ? value : null;

    private static string? BlockText(IElement? element)
    {
        if (element is null)
            return null;

        var text = new StringBuilder();
        bool pendingBreak = true;
        AppendText(element, text, ref pendingBreak);
        return Paragraphs(text.ToString());
    }

    private static void AppendText(INode node, StringBuilder text, ref bool pendingBreak)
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

    private static string? MarkupText(string? markup) => markup is null ? null
        : Paragraphs(WebUtility.HtmlDecode(Tags().Replace(LineBreak().Replace(markup.Replace("\r\n", "\n", StringComparison.Ordinal), "\n"), "")));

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

    private static string? Collapse(string? text) =>
        text is null ? null : Spaces().Replace(text, " ").Trim() is { Length: > 0 } value ? value : null;

    private static decimal? PositiveDecimal(string? text) =>
        decimal.TryParse(text?.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value)
        && value > 0 ? value / 1.000000000000000000000000000000000m : null;

    private static decimal? Money(string? text) =>
        text is not null && MoneyValue().Match(text) is { Success: true } match
            ? PositiveDecimal(Spaces().Replace(match.Value, "")) : null;

    private static int? WholeNumber(string? text) =>
        int.TryParse(Spaces().Replace(text ?? "", ""), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number)
            ? number : null;

    private static string? SafeUrl(Uri page, string? href) =>
        href is { Length: > 0 and <= RealtingSourceFields.UrlLimit } && Uri.TryCreate(page, href, out var url)
        && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && url.UserInfo.Length == 0 ? url.AbsoluteUri : null;

    private static Uri? Resolve(Uri page, string? href) =>
        !string.IsNullOrWhiteSpace(href) && Uri.TryCreate(page, href, out var url) && IsPublic(url) ? url : null;

    private static bool IsPublic(Uri url) => url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort
        && url.IdnHost == RealtingSourceAdapter.Host && url.UserInfo.Length == 0 && url.Fragment.Length == 0
        && url.AbsoluteUri.Length <= RealtingSourceFields.UrlLimit;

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

    private static IEnumerable<JsonElement> Flatten(JsonElement node) => node.ValueKind switch
    {
        JsonValueKind.Array => node.EnumerateArray().SelectMany(Flatten),
        JsonValueKind.Object when Property(node, "@graph") is { ValueKind: JsonValueKind.Array } graph => graph.EnumerateArray().SelectMany(Flatten),
        JsonValueKind.Object => new[] { node },
        _ => Array.Empty<JsonElement>(),
    };

    private static JsonElement Parse(string text)
    {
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

    private static IEnumerable<string> Types(JsonElement node) => Property(node, "@type") switch
    {
        { ValueKind: JsonValueKind.String } type => [type.GetString()!],
        { ValueKind: JsonValueKind.Array } types => types.EnumerateArray()
            .Where(type => type.ValueKind == JsonValueKind.String).Select(type => type.GetString()!),
        _ => [],
    };

    private static bool IsType(JsonElement node, string type) => Types(node).Contains(type, StringComparer.Ordinal);

    private static bool IsTyped(JsonElement node) => Types(node).Any();

    private static JsonElement Property(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) ? value : default;

    private static string? Scalar(JsonElement node, string key)
    {
        JsonElement value = Property(node, key);
        return value.ValueKind switch
        {
            JsonValueKind.String when value.GetString()?.Trim() is { Length: > 0 } text => text,
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
    }

    private static IEnumerable<JsonElement> Items(JsonElement array) =>
        array.ValueKind == JsonValueKind.Array ? array.EnumerateArray() : [];

    private static Result<CaptureReadResult> Invalid(string message) =>
        Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(message));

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

    private sealed record Spec(string Section, string Label, string? Value);

    private readonly record struct Graph(JsonElement Property, JsonElement Offer, JsonElement Agent);
}
