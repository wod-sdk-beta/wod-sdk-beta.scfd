using System.Globalization;
using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Reads the public listing JSON and emits the URL a renter opens in Joymee.</summary>
public sealed class JoymeeCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string ParserVersion = "joymee-json@2";
    private const string Site = "Joymee";
    private const int LongTermRent = 2;
    private const int Apartment = 1;
    private const int Tashkent = 59;
    private const int Active = 1;

    private static readonly Dictionary<string, string> Filters = new(StringComparer.Ordinal)
    {
        ["deal_type"] = "2", ["property_type"] = "1", ["region"] = "59", ["ordering"] = "newest", ["perPagePlain"] = "5",
    };

    /// <inheritdoc />
    public string Key => "joymee-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return IsSafe(destination)
            && (ListingId(destination) is not null || PageNumber(destination) is not null);
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return IsAllowed(document.FinalUrl) && document.StatusCode == 200;
    }

    /// <inheritdoc />
    public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(document) || !IsAllowed(document.RequestUrl))
            return Task.FromResult(Refused(JoymeeTexts.AddressRequired));

        try
        {
            using var json = JsonDocument.Parse(document.Body);
            long? requested = ListingId(document.RequestUrl);
            long? landed = ListingId(document.FinalUrl);
            return Task.FromResult(requested != landed
                ? Refused(JoymeeTexts.Redirected)
                : landed is { } id ? ReadListing(document, json.RootElement, id) : Discover(document, json.RootElement));
        }
        catch (JsonException)
        {
            return Task.FromResult(Refused(PageTexts.ListingJsonMissing.ToError(AppErrorType.Validation, [("site", Site)])));
        }
    }

    private static Result<CaptureReadResult> Discover(FetchedDocument document, JsonElement root)
    {
        int? page = PageNumber(document.FinalUrl);
        var results = SourceJson.Property(root, "results");

        if (page is not { } current || current != PageNumber(document.RequestUrl)
            || SourceJson.Integer(root, "page") != current || results.ValueKind != JsonValueKind.Array)
            return Refused(JoymeeTexts.CatalogPageUnidentified);

        var found = results.EnumerateArray().Select(item => SourceJson.Integer(item, "id")).OfType<long>()
            .Where(id => id > 0).Distinct().Select(id => new DiscoveredUrl
            {
                Url = $"https://{JoymeeSourceAdapter.Host}{JoymeeSourceAdapter.Path}{id}/",
                ExternalKey = id.ToString(CultureInfo.InvariantCulture),
            }).ToList();

        if (results.GetArrayLength() > 0 && found.Count == 0)
            return Refused(JoymeeTexts.ResultsWithoutIds);

        if (Uri.TryCreate(SourceJson.TextOrNumber(root, "next"), UriKind.Absolute, out var next) && IsSafe(next)
            && PageNumber(next) == current + 1)
            found.Add(new() { Url = next.AbsoluteUri, IsListing = true });

        return Result<CaptureReadResult>.Ok(new() { Discovered = found, IsComplete = false });
    }

    private Result<CaptureReadResult> ReadListing(
        FetchedDocument document,
        JsonElement root,
        long id)
    {
        if (SourceJson.Integer(root, "id") != id || SourceJson.TextOrNumber(root, "title") is not { } title)
            return Refused(JoymeeTexts.ListingUnidentified);

        var region = SourceJson.Property(root, "region");
        long? status = SourceJson.Integer(root, "status"), dealType = SourceJson.Integer(root, "deal_type");
        long? propertyType = SourceJson.Integer(root, "property_type"), regionId = SourceJson.Integer(region, "id");

        // A listing outside the scope says so; one that says nothing is a page this reader does not know.
        if (status is null || dealType is null || propertyType is null || regionId is null)
            return Refused(JoymeeTexts.ListingIncomplete);

        if (status != Active || dealType != LongTermRent || propertyType != Apartment || regionId != Tashkent)
            return Result<CaptureReadResult>.Ok(new() { IsComplete = false });

        string externalKey = id.ToString(CultureInfo.InvariantCulture);
        string url = $"https://joymee.uz/announcements/{externalKey}";
        var text = SourceJson.TextOrNumber(root, "description");
        var price = SourceJson.Property(root, "pricing");
        var amount = SourceJson.TextOrNumber(price, "price");
        var currency = SourceJson.Integer(price, "currency") switch { 1 => "UZS", 2 => "USD", _ => null };
        var priceText = amount is not null ? string.Join(' ', new[] { amount, currency }.OfType<string>()) : null;
        var district = SourceJson.TextOrNumber(SourceJson.Property(root, "district"), "name");
        var seller = SourceJson.Property(root, "seller");
        var detail = SourceJson.Property(root, "detail");
        var location = SourceJson.Property(root, "location");
        var sellerName = string.Join(' ', new[] { SourceJson.TextOrNumber(seller, "first_name"), SourceJson.TextOrNumber(seller, "last_name") }.OfType<string>());
        string? postedAtText = SourceJson.TextOrNumber(root, "ads_at");
        var published = WoD.Sdk.Beta.Be.Scfd.Sources.ContentSourcePostDates.Instant(postedAtText);
        var attributes = Attributes(detail);
        var (images, media) = ImagesAndMedia(root);

        var metadata = JsonSerializer.SerializeToElement(new
        {
            reader = "page", source = Key, title, text,
            sourceFields = new
            {
                schema = JoymeeSourceFields.Schema, parserVersion = ParserVersion,
                fields = new
                {
                    title, description = text, priceText, postedAtText, sellerName, city = SourceJson.TextOrNumber(region, "name"), district,
                    imageUrls = images, attributes,
                    externalId = externalKey,
                    addressLine = SourceJson.String(root, "address_line"),
                    advertiserType = NumberOrText(root, "advertiser_type"),
                    publisherVerified = SourceJson.Boolean(seller, "is_verified"),
                    previousPrice = NumberOrText(root, "previous_price"),
                    category = NumberOrText(root, "category"),
                    dealType = NumberOrText(root, "deal_type"),
                    propertyType = NumberOrText(root, "property_type"),
                    detail = detail.ValueKind == JsonValueKind.Object ? new
                    {
                        apartment_type = NumberOrText(detail, "apartment_type"),
                        area_m2 = NumberOrText(detail, "area_m2"),
                        floor_number = NumberOrText(detail, "floor_number"),
                        floors_count = NumberOrText(detail, "floors_count"),
                        repair = NumberOrText(detail, "repair"),
                        room_quantity = NumberOrText(detail, "room_quantity"),
                    } : null,
                    pricing = price.ValueKind == JsonValueKind.Object ? new
                    {
                        currency = NumberOrText(price, "currency"),
                        currency_display = SourceJson.String(price, "currency_display"),
                        price = NumberOrText(price, "price"),
                        price_from = NumberOrText(price, "price_from"),
                        price_to = NumberOrText(price, "price_to"),
                    } : null,
                    location = location.ValueKind == JsonValueKind.Object ? new
                    {
                        latitude = NumberOrText(location, "latitude"),
                        longitude = NumberOrText(location, "longitude"),
                    } : null,
                    media,
                },
            },
        });
        var product = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@type"] = "Product", ["name"] = title, ["description"] = text, ["url"] = url, ["image"] = images,
            ["offers"] = new { price = amount, priceCurrency = currency },
        });
        var capture = new Capture
        {
            ExternalKey = externalKey, Url = url, OriginKey = "joymee.uz:ad:" + externalKey,
            RequestUrl = document.RequestUrl.AbsoluteUri, FinalUrl = document.FinalUrl.AbsoluteUri,
            CapturedAtUtc = document.FetchedAtUtc, PublishedAtUtc = published,
            HttpStatus = document.StatusCode, ContentType = document.ContentType, Body = document.Body,
            ContentProjection = JsonSerializer.Serialize(new { externalKey, product, metadata }),
            Structured = [product, metadata],
            Media = images.Select(image => new CaptureMedia { Url = image, Type = MediaType.Image }).ToArray(),
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture], IsComplete = false });
    }

    private static Dictionary<string, string> Attributes(JsonElement detail)
    {
        var result = new Dictionary<string, string>
        {
            ["Тип сделки"] = "Долгосрочная аренда",
            ["Тип объекта"] = "Квартира",
        };
        foreach (var (key, label) in new[]
        {
            ("room_quantity", "Количество комнат"), ("area_m2", "Общая площадь, м²"),
            ("floor_number", "Этаж"), ("floors_count", "Этажность дома"),
        })
            if (SourceJson.TextOrNumber(detail, key) is { } text)
                result[label] = text;

        return result;
    }

    private static (string[] Images, IReadOnlyList<object> Media) ImagesAndMedia(JsonElement root)
    {
        var items = SourceJson.Property(root, "media");

        if (items.ValueKind != JsonValueKind.Array)
            return ([], []);

        var images = new List<string>();
        var media = new List<object>();
        foreach (var item in items.EnumerateArray())
        {
            var file = SourceJson.Property(item, "file");
            var url = SourceJson.String(file, "url");

            if (!Uri.TryCreate(url, UriKind.Absolute, out var image) || image.Scheme != Uri.UriSchemeHttps
                || image.IdnHost != "cdn.joymeemedia.uz" || image.UserInfo.Length != 0 || !image.IsDefaultPort)
                continue;

            images.Add(url!);
            media.Add(new
            {
                file = new { id = NumberOrText(file, "id"), url },
                order = NumberOrText(item, "order"),
                is_cover = SourceJson.Boolean(item, "is_cover"),
            });
        }

        return ([.. images.Distinct(StringComparer.Ordinal)], media);
    }

    private static bool IsSafe(Uri uri)
    {
        return uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort
            && uri.IdnHost == JoymeeSourceAdapter.Host && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;
    }

    private static long? ListingId(Uri uri)
    {
        if (uri.Query.Length != 0 || !uri.AbsolutePath.StartsWith(JoymeeSourceAdapter.Path, StringComparison.Ordinal))
            return null;

        var value = uri.AbsolutePath[JoymeeSourceAdapter.Path.Length..].TrimEnd('/');
        return long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0 ? id : null;
    }

    private static int? PageNumber(Uri uri)
    {
        if (uri.AbsolutePath != JoymeeSourceAdapter.Path)
            return null;

        var parameters = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);

        if (parameters.Length != Filters.Count + 1)
            return null;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int page = 0;
        foreach (var parameter in parameters)
        {
            var parts = parameter.Split('=', 2);

            if (parts.Length != 2 || !seen.Add(parts[0]))
                return null;

            if (parts[0] == "page")
            {
                if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out page) || page < 1)
                    return null;
            }
            else if (!Filters.TryGetValue(parts[0], out var expected) || parts[1] != expected)
                return null;
        }

        return page > 0 ? page : null;
    }

    private static JsonElement? NumberOrText(JsonElement node, string name)
    {
        return SourceJson.Property(node, name) switch
        {
            { ValueKind: JsonValueKind.Number or JsonValueKind.String } value => value,
            _ => null,
        };
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.Validation));
    }

    private static Result<CaptureReadResult> Refused(AppError error)
    {
        return Result<CaptureReadResult>.Fail(error);
    }
}
