using System.Text.Json;
using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;
using static WoW.Two.Sdk.Beta.Be.Scfd.Extraction.ListingFieldInput;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Olx;

/// <summary>Maps an OLX ad's native fields (<c>olx.ad.v1</c>) for listing work: the housing projection from its category path
/// and its Russian and Uzbek attribute labels, the attribute lines and the seller badge.</summary>
public sealed partial class OlxSourceAdapter : IListingFieldMap
{
    /// <inheritdoc />
    public string FieldSchema => OlxSourceFields.Schema;

    /// <inheritdoc />
    public bool ShouldPromptAttributes => true;

    /// <inheritdoc />
    /// <remarks>Reads <c>business</c> or <c>private</c> from the ad's <c>isBusiness</c> flag, else from the seller badge among its
    /// attributes (<c>Бизнес</c>, <c>Частное лицо</c>, <c>Biznes</c>, <c>Jismoniy shaxs</c>), else <c>unknown</c>.</remarks>
    public string Seller(JsonElement fields)
    {
        if (fields.TryGetProperty("isBusiness", out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return flag.ValueKind == JsonValueKind.True ? "business" : "private";

        if (fields.TryGetProperty("attributes", out var attributes) && attributes.ValueKind == JsonValueKind.Object)
            foreach (var attribute in attributes.EnumerateObject())
                foreach (string text in new[] { attribute.Name, attribute.Value.ValueKind == JsonValueKind.String ? attribute.Value.GetString() ?? "" : "" })
                    switch (Badge(text))
                    {
                        case "business":
                            return "business";
                        case "private":
                            return "private";
                    }

        return "unknown";
    }

    /// <inheritdoc />
    public ListingProjection? Project(ListingFieldInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        if (Boolean(input.Native("isJob")?.Raw) is true) return null;

        var category = input.Native("categoryPath");
        if (category is null && Uri.TryCreate(input.SourceUrl, UriKind.Absolute, out var uri) && HousingKind(uri.AbsolutePath) is not null)
            category = new(uri.AbsolutePath, "/link/url");
        var route = category?.Raw;
        var kind = HousingKind(route);
        if (kind is { } && category is { }) input.Record("/property/type", category, "categoryPath");
        if (kind is null)
        {
            var apartment = input.Attribute("В квартире есть", "Kvartirada bor");
            if (apartment is null && input.Attribute("Этаж", "Qavat") is not null)
                apartment = input.Attribute("Этажность дома", "Qavatlar soni");

            if (apartment is null) return null;

            kind = ListingPropertyType.Apartment;
            input.Record("/property/type", apartment, "categoryFields");
        }

        var layout = input.Attribute("Планировка", "Rejalashtirish", "Joylashuvi");
        var connectivity = Alias(layout?.Raw, Connectivity);
        var style = Alias(layout?.Raw, Layouts);
        if (connectivity is not null) input.Record("/unit/roomConnectivityType", layout, "sourceLabel");
        else if (style is not null) input.Record("/unit/layoutType", layout, "sourceLabel");
        else input.Reject("/unit/layoutType", layout, "unmappedLabel");

        var bath = input.Attribute("Санузел", "Sanuzel");
        var bathroomsMin = AliasKey(bath?.Raw) is "2 санузла и более" or "2 и более" ? (short?)2 : null;
        var arrangement = bathroomsMin is null ? input.Enum("/unit/bathroomArrangementType", bath, Bathrooms) : null;
        if (bathroomsMin is not null) input.Record("/unit/bathroomsMin", bath, "lowerBound");

        var finish = input.Attribute("Ремонт", "Ta’mir", "Ta'mir", "Ta'mirlash");
        var stage = Alias(finish?.Raw, Finishes);
        var renovation = Alias(finish?.Raw, Renovations);
        if (stage is not null) input.Record("/property/finishingType", finish, "sourceLabel");
        else if (renovation is not null) input.Record("/property/renovationType", finish, "sourceLabel");
        else input.Reject("/property/renovationType", finish, "unmappedLabel");

        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Attribute("Количество комнат", "Xonalar soni", "Xonalar"), 0, 250),
            Floor: input.Count("/unit/floor", input.Attribute("Этаж", "Qavat"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors", input.Attribute("Этажность дома", "Qavatlar soni"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Attribute("Общая площадь", "Общая площадь, м²", "Umumiy maydon", "Maydon")),
            LivingAreaM2: input.Area("/unit/livingAreaM2", input.Attribute("Жилая площадь", "Yashash maydoni")),
            KitchenAreaM2: input.Area("/unit/kitchenAreaM2", input.Attribute("Площадь кухни", "Oshxona maydoni")),
            LotAreaM2: input.LotArea(input.Attribute("Площадь участка", "Yer maydoni", "Uchastka maydoni")),
            CeilingHeightM: input.Ceiling(input.Attribute("Высота потолков", "Shift balandligi")),
            BathroomArrangementType: arrangement,
            BathroomsMin: bathroomsMin,
            FurnishingType: input.Furnishing(input.Attribute("Меблирована", "Меблирован", "Mebelli")),
            LayoutType: style,
            RoomConnectivityType: connectivity);
        input.CheckMeasurements(unit, kind.Value);
        var transaction = TransactionFromRoute(route);
        if (transaction is not null) input.Record("/offers/0/transactionType", category, "categoryPath");
        var current = OlxPrice(input);
        var negotiable = input.Bool("/offers/0/isNegotiable", input.Native("isNegotiable") ?? input.Native("price", "negotiable"));
        var commission = input.Bool("/offers/0/hasCommission", input.Attribute("Комиссионные", "Komissiya"));
        var offers = current is not null || transaction is not null || commission is not null || negotiable is not null
            ? new[] { new ListingOffer(transaction, input.Period(input.Native("pricing", "period") ?? input.Attribute("Период аренды")), current, null, negotiable, commission) }
            : [];

        var publisherFlag = input.Native("isBusiness");
        var business = Boolean(publisherFlag?.Raw);
        var sellerBadge = input.Attribute("Бизнес", "Частное лицо", "Biznes", "Jismoniy shaxs");
        ListingAccountClassType? account = business switch
        {
            true => ListingAccountClassType.Business,
            false => ListingAccountClassType.PrivateIndividual,
            _ => Alias(sellerBadge?.Raw, PublisherClasses),
        };
        if (account is not null) input.Record("/publisher/accountClassType", business is null ? sellerBadge : publisherFlag, "sourceField");

        return new()
        {
            Property = new(kind,
                input.Enum("/property/marketSegmentType", input.Attribute("Тип жилья", "Uy-joy turi"), MarketSegments),
                input.Enum("/property/constructionType", input.Attribute("Тип строения", "Материал стен", "Qurilish turi", "Devor materiali"), Construction),
                input.Year(input.Attribute("Год постройки", "Qurilgan yili"), input.Attribute("Год постройки/сдачи")),
                stage, renovation),
            Unit = unit,
            Offers = offers,
            Place = input.Place(input.Native("location", "cityName"), input.Native("location", "districtName"),
                null, input.Native("map", "lat"), input.Native("map", "lon")),
            Features = Features(input),
            Publisher = account is null ? null : new(account, null),
            Mapping = input.Mapping,
        };
    }

    private static ListingFeature[] Features(ListingFieldInput input)
    {
        var results = new List<ListingFeature>();
        input.AddFeatures(results, input.Attribute("В квартире есть", "Kvartirada bor"), ListingFeatureScopeType.Unit, UnitFeatures);
        input.AddFeatures(results, input.Attribute("Рядом есть", "Yaqinida"), ListingFeatureScopeType.Nearby, NearbyFeatures);
        input.AddFeatures(results, input.Attribute("Коммуникации"), ListingFeatureScopeType.Building, UtilityFeatures);
        return results.ToArray();
    }

    private static ListingMoney? OlxPrice(ListingFieldInput input)
    {
        var providerCurrency = input.Native("price", "regularPrice", "currencyCode");
        var currency = Currency(providerCurrency?.Raw);
        if (currency is not null) input.Record("/offers/0/price/currency", providerCurrency, "sourceField");
        else input.Reject("/offers/0/price/currency", providerCurrency, "unknownCurrency");
        var current = input.Money(input.Native("price", "regularPrice", "value"), currency, input.Native("priceText"));

        if (current?.Amount == 0 && Boolean(input.Native("price", "free")?.Raw) is not true
            && !IsFreeText(current.Raw))
        {
            input.Flag("unconfirmedZeroPrice");
            return current with { Amount = null };
        }

        return current;
    }

    private static bool IsFreeText(string? raw) => AliasKey(raw) is "бесплатно" or "bepul";

    private static ListingPropertyType? HousingKind(string? path)
    {
        if (path is null) return null;

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (!parts.Contains("nedvizhimost") && !parts.Contains("kochmas-mulk")) return null;
        if (parts.Any(part => part is "kvartiry" or "kvartiralar")) return ListingPropertyType.Apartment;
        if (parts.Any(part => part is "doma" or "uylar")) return ListingPropertyType.House;
        if (parts.Any(part => part is "komnaty" or "xonalar")) return ListingPropertyType.Room;
        if (parts.Any(part => part is "zemlya" or "yer-uchastkalari")) return ListingPropertyType.Land;

        return null;
    }

    private static ListingTransactionType? TransactionFromRoute(string? path)
    {
        var parts = path?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];

        if (parts.Any(part => part is "arenda-dolgosrochnaya" or "arenda" or "posutochno_pochasovo" or "ijara"))
            return ListingTransactionType.Rent;

        return parts.Any(part => part is "prodazha" or "sotish" or "sotuv") ? ListingTransactionType.Sale : null;
    }

    /// <summary>Reads a seller badge, compared single-spaced, lowercased and with <c>ё</c> as <c>е</c>.</summary>
    private static string Badge(string text) => BadgeSpace().Replace(text, " ").Trim().ToLowerInvariant().Replace('ё', 'е') switch
    {
        "бизнес" or "biznes" or "business" => "business",
        "частное лицо" or "jismoniy shaxs" or "private" => "private",
        _ => "",
    };

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex BadgeSpace();

    private static readonly IReadOnlyDictionary<string, ListingMarketSegmentType> MarketSegments = Aliases(
        ("Новостройки", ListingMarketSegmentType.NewBuild), ("Новостройка", ListingMarketSegmentType.NewBuild),
        ("Вторичный рынок", ListingMarketSegmentType.Resale), ("Ikkilamchi bozor", ListingMarketSegmentType.Resale));

    private static readonly IReadOnlyDictionary<string, ListingConstructionType> Construction = Aliases(
        ("Кирпичный", ListingConstructionType.Brick), ("Панельный", ListingConstructionType.Panel), ("Монолитный", ListingConstructionType.Monolith),
        ("Блочный", ListingConstructionType.Block), ("Деревянный", ListingConstructionType.Wood),
        ("G'ishtli", ListingConstructionType.Brick), ("Panel", ListingConstructionType.Panel), ("Monolit", ListingConstructionType.Monolith));

    private static readonly IReadOnlyDictionary<string, ListingRoomConnectivityType> Connectivity = Aliases(
        ("Раздельная", ListingRoomConnectivityType.Separate), ("Смежная", ListingRoomConnectivityType.Adjacent),
        ("Смежно-раздельная", ListingRoomConnectivityType.Mixed), ("Alohida", ListingRoomConnectivityType.Separate));

    private static readonly IReadOnlyDictionary<string, ListingLayoutType> Layouts = Aliases(
        ("Студия", ListingLayoutType.Studio), ("Studiya", ListingLayoutType.Studio), ("Многоуровневая", ListingLayoutType.MultiLevel),
        ("Пентхаус", ListingLayoutType.Penthouse), ("Малосемейка", ListingLayoutType.CompactFamily));

    private static readonly IReadOnlyDictionary<string, ListingFinishingType> Finishes = Aliases(
        ("Черновая отделка", ListingFinishingType.Shell), ("Предчистовая отделка", ListingFinishingType.PreFinish),
        ("Чистовая отделка", ListingFinishingType.Finished));

    private static readonly IReadOnlyDictionary<string, ListingRenovationType> Renovations = Aliases(
        ("Евроремонт", ListingRenovationType.Euro), ("Yevrota'mir", ListingRenovationType.Euro),
        ("Авторский проект", ListingRenovationType.Designer), ("Средний", ListingRenovationType.Average),
        ("Требует ремонта", ListingRenovationType.NeedsRepair));

    private static readonly IReadOnlyDictionary<string, ListingBathroomArrangementType> Bathrooms = Aliases(
        ("Раздельный", ListingBathroomArrangementType.Separate), ("Совмещенный", ListingBathroomArrangementType.Combined));

    private static readonly IReadOnlyDictionary<string, ListingAccountClassType> PublisherClasses = Aliases(
        ("Бизнес", ListingAccountClassType.Business), ("Biznes", ListingAccountClassType.Business),
        ("Частное лицо", ListingAccountClassType.PrivateIndividual), ("Jismoniy shaxs", ListingAccountClassType.PrivateIndividual));

    private static readonly IReadOnlyDictionary<string, string> UnitFeatures = Aliases(
        ("Кухня", "kitchen"), ("Интернет", "internet"), ("Балкон", "balcony"), ("Холодильник", "refrigerator"),
        ("Кондиционер", "airConditioning"), ("Стиральная машина", "washingMachine"), ("Телевизор", "television"),
        ("Кабельное ТВ", "cableTv"), ("Телефон", "landline"));

    private static readonly IReadOnlyDictionary<string, string> NearbyFeatures = Aliases(
        ("Больница, поликлиника", "medicalFacility"), ("Школа", "school"), ("Детская площадка", "playground"),
        ("Детский сад", "kindergarten"), ("Остановки", "transitStop"), ("Парк, зелёная зона", "park"),
        ("Развлекательные заведения", "entertainment"), ("Рестораны, кафе", "dining"),
        ("Стоянка", "parking"), ("Супермаркет, магазины", "shops"));

    private static readonly IReadOnlyDictionary<string, string> UtilityFeatures = Aliases(
        ("Газ", "gas"), ("Вода", "water"), ("Электричество", "electricity"), ("Отопление", "heating"),
        ("Канализация", "sewer"));
}
