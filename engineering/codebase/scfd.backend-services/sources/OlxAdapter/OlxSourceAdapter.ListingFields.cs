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
        if (kind is { } && category is { }) input.Record("/property/kind", category, "categoryPath");
        if (kind is null)
        {
            var apartment = input.Attribute("В квартире есть", "Kvartirada bor");
            if (apartment is null && input.Attribute("Этаж", "Qavat") is not null)
                apartment = input.Attribute("Этажность дома", "Qavatlar soni");

            if (apartment is null) return null;

            kind = ListingPropertyKind.Apartment;
            input.Record("/property/kind", apartment, "categoryFields");
        }

        var layout = input.Attribute("Планировка", "Rejalashtirish", "Joylashuvi");
        var connectivity = Alias(layout?.Raw, Connectivity);
        var style = Alias(layout?.Raw, Layouts);
        if (connectivity is not null) input.Record("/unit/roomConnectivity", layout, "sourceLabel");
        else if (style is not null) input.Record("/unit/layout", layout, "sourceLabel");
        else input.Reject("/unit/layout", layout, "unmappedLabel");

        var bath = input.Attribute("Санузел", "Sanuzel");
        var bathroomsMin = AliasKey(bath?.Raw) is "2 санузла и более" or "2 и более" ? (short?)2 : null;
        var arrangement = bathroomsMin is null ? input.Enum("/unit/bathroomArrangement", bath, Bathrooms) : null;
        if (bathroomsMin is not null) input.Record("/unit/bathroomsMin", bath, "lowerBound");

        var finish = input.Attribute("Ремонт", "Ta’mir", "Ta'mir", "Ta'mirlash");
        var stage = Alias(finish?.Raw, Finishes);
        var renovation = Alias(finish?.Raw, Renovations);
        if (stage is not null) input.Record("/property/finishing", finish, "sourceLabel");
        else if (renovation is not null) input.Record("/property/renovation", finish, "sourceLabel");
        else input.Reject("/property/renovation", finish, "unmappedLabel");

        var unit = new ListingUnit(
            Rooms: input.Count("/unit/rooms", input.Attribute("Количество комнат", "Xonalar soni", "Xonalar"), 0, 250),
            Floor: input.Count("/unit/floor", input.Attribute("Этаж", "Qavat"), -20, 300),
            BuildingFloors: input.Count("/unit/buildingFloors", input.Attribute("Этажность дома", "Qavatlar soni"), 1, 300),
            TotalAreaM2: input.Area("/unit/totalAreaM2", input.Attribute("Общая площадь", "Общая площадь, м²", "Umumiy maydon", "Maydon")),
            LivingAreaM2: input.Area("/unit/livingAreaM2", input.Attribute("Жилая площадь", "Yashash maydoni")),
            KitchenAreaM2: input.Area("/unit/kitchenAreaM2", input.Attribute("Площадь кухни", "Oshxona maydoni")),
            LotAreaM2: input.LotArea(input.Attribute("Площадь участка", "Yer maydoni", "Uchastka maydoni")),
            CeilingHeightM: input.Ceiling(input.Attribute("Высота потолков", "Shift balandligi")),
            BathroomArrangement: arrangement,
            BathroomsMin: bathroomsMin,
            Furnishing: input.Furnishing(input.Attribute("Меблирована", "Меблирован", "Mebelli")),
            Layout: style,
            RoomConnectivity: connectivity);
        input.CheckMeasurements(unit, kind.Value);
        var transaction = TransactionFromRoute(route);
        if (transaction is not null) input.Record("/offers/0/transaction", category, "categoryPath");
        var current = OlxPrice(input);
        var negotiable = input.Bool("/offers/0/isNegotiable", input.Native("isNegotiable") ?? input.Native("price", "negotiable"));
        var commission = input.Bool("/offers/0/hasCommission", input.Attribute("Комиссионные", "Komissiya"));
        var offers = current is not null || transaction is not null || commission is not null || negotiable is not null
            ? new[] { new ListingOffer(transaction, input.Period(input.Native("pricing", "period") ?? input.Attribute("Период аренды")), current, null, negotiable, commission) }
            : [];

        var publisherFlag = input.Native("isBusiness");
        var business = Boolean(publisherFlag?.Raw);
        var sellerBadge = input.Attribute("Бизнес", "Частное лицо", "Biznes", "Jismoniy shaxs");
        ListingAccountClass? account = business switch
        {
            true => ListingAccountClass.Business,
            false => ListingAccountClass.PrivateIndividual,
            _ => Alias(sellerBadge?.Raw, PublisherClasses),
        };
        if (account is not null) input.Record("/publisher/accountClass", business is null ? sellerBadge : publisherFlag, "sourceField");

        return new()
        {
            Property = new(kind,
                input.Enum("/property/marketSegment", input.Attribute("Тип жилья", "Uy-joy turi"), MarketSegments),
                input.Enum("/property/construction", input.Attribute("Тип строения", "Материал стен", "Qurilish turi", "Devor materiali"), Construction),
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
        input.AddFeatures(results, input.Attribute("В квартире есть", "Kvartirada bor"), ListingFeatureScope.Unit, UnitFeatures);
        input.AddFeatures(results, input.Attribute("Рядом есть", "Yaqinida"), ListingFeatureScope.Nearby, NearbyFeatures);
        input.AddFeatures(results, input.Attribute("Коммуникации"), ListingFeatureScope.Building, UtilityFeatures);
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

    private static ListingPropertyKind? HousingKind(string? path)
    {
        if (path is null) return null;

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (!parts.Contains("nedvizhimost") && !parts.Contains("kochmas-mulk")) return null;
        if (parts.Any(part => part is "kvartiry" or "kvartiralar")) return ListingPropertyKind.Apartment;
        if (parts.Any(part => part is "doma" or "uylar")) return ListingPropertyKind.House;
        if (parts.Any(part => part is "komnaty" or "xonalar")) return ListingPropertyKind.Room;
        if (parts.Any(part => part is "zemlya" or "yer-uchastkalari")) return ListingPropertyKind.Land;

        return null;
    }

    private static ListingTransaction? TransactionFromRoute(string? path)
    {
        var parts = path?.Split('/', StringSplitOptions.RemoveEmptyEntries) ?? [];

        if (parts.Any(part => part is "arenda-dolgosrochnaya" or "arenda" or "posutochno_pochasovo" or "ijara"))
            return ListingTransaction.Rent;

        return parts.Any(part => part is "prodazha" or "sotish" or "sotuv") ? ListingTransaction.Sale : null;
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

    private static readonly IReadOnlyDictionary<string, ListingMarketSegment> MarketSegments = Aliases(
        ("Новостройки", ListingMarketSegment.NewBuild), ("Новостройка", ListingMarketSegment.NewBuild),
        ("Вторичный рынок", ListingMarketSegment.Resale), ("Ikkilamchi bozor", ListingMarketSegment.Resale));

    private static readonly IReadOnlyDictionary<string, ListingConstruction> Construction = Aliases(
        ("Кирпичный", ListingConstruction.Brick), ("Панельный", ListingConstruction.Panel), ("Монолитный", ListingConstruction.Monolith),
        ("Блочный", ListingConstruction.Block), ("Деревянный", ListingConstruction.Wood),
        ("G'ishtli", ListingConstruction.Brick), ("Panel", ListingConstruction.Panel), ("Monolit", ListingConstruction.Monolith));

    private static readonly IReadOnlyDictionary<string, ListingRoomConnectivity> Connectivity = Aliases(
        ("Раздельная", ListingRoomConnectivity.Separate), ("Смежная", ListingRoomConnectivity.Adjacent),
        ("Смежно-раздельная", ListingRoomConnectivity.Mixed), ("Alohida", ListingRoomConnectivity.Separate));

    private static readonly IReadOnlyDictionary<string, ListingLayout> Layouts = Aliases(
        ("Студия", ListingLayout.Studio), ("Studiya", ListingLayout.Studio), ("Многоуровневая", ListingLayout.MultiLevel),
        ("Пентхаус", ListingLayout.Penthouse), ("Малосемейка", ListingLayout.CompactFamily));

    private static readonly IReadOnlyDictionary<string, ListingFinishing> Finishes = Aliases(
        ("Черновая отделка", ListingFinishing.Shell), ("Предчистовая отделка", ListingFinishing.PreFinish),
        ("Чистовая отделка", ListingFinishing.Finished));

    private static readonly IReadOnlyDictionary<string, ListingRenovation> Renovations = Aliases(
        ("Евроремонт", ListingRenovation.Euro), ("Yevrota'mir", ListingRenovation.Euro),
        ("Авторский проект", ListingRenovation.Designer), ("Средний", ListingRenovation.Average),
        ("Требует ремонта", ListingRenovation.NeedsRepair));

    private static readonly IReadOnlyDictionary<string, ListingBathroomArrangement> Bathrooms = Aliases(
        ("Раздельный", ListingBathroomArrangement.Separate), ("Совмещенный", ListingBathroomArrangement.Combined));

    private static readonly IReadOnlyDictionary<string, ListingAccountClass> PublisherClasses = Aliases(
        ("Бизнес", ListingAccountClass.Business), ("Biznes", ListingAccountClass.Business),
        ("Частное лицо", ListingAccountClass.PrivateIndividual), ("Jismoniy shaxs", ListingAccountClass.PrivateIndividual));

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
