using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents one native value an <see cref="IListingFieldMap"/> reads: the raw text and where the capture holds it.</summary>
/// <param name="Raw">The value as the source gave it.</param>
/// <param name="Path">The JSON pointer, under <c>/fields</c> for a native field or <c>/post</c> for the post's own extras.</param>
public sealed record ListingNativeValue(string Raw, string Path);

/// <summary>Reads one post's native fields for an <see cref="IListingFieldMap"/>: it finds values by path or by attribute
/// label, parses them by the shared housing rules and records each value's evidence, the values it could not read and the
/// quality flags the projection carries.</summary>
public sealed partial class ListingFieldInput
{
    private readonly JsonElement fields;
    private readonly Dictionary<string, ListingNativeValue> attributes;
    private readonly List<ListingEvidence> evidence = [];
    private readonly List<ListingUnknownValue> unknown = [];
    private readonly HashSet<string> flags = new(StringComparer.Ordinal);

    /// <summary>Initializes the input over one post's native fields.</summary>
    /// <param name="fields">The <c>fields</c> object of the post's <c>source</c> extra.</param>
    /// <param name="envelope">The post, whose structured extras can back a price.</param>
    /// <param name="sourceUrl">The source link, when known.</param>
    /// <param name="mapping">The native schema, parser and mapping version the projection records.</param>
    public ListingFieldInput(JsonElement fields, PostEnvelope envelope, string? sourceUrl, ListingMapping mapping)
    {
        this.fields = fields;
        Envelope = envelope;
        SourceUrl = sourceUrl;
        Mapping = mapping;
        attributes = ReadAttributes(fields);
    }

    /// <summary>Gets the post the fields belong to.</summary>
    public PostEnvelope Envelope { get; }

    /// <summary>Gets the source link, when known.</summary>
    public string? SourceUrl { get; }

    /// <summary>Gets the native schema, parser and mapping version the projection records.</summary>
    public ListingMapping Mapping { get; }

    /// <summary>Gets each recorded value's source within the capture, in the order recorded.</summary>
    public IReadOnlyList<ListingEvidence> Evidence => evidence;

    /// <summary>Gets the present native values that could not be normalized, in the order rejected.</summary>
    public IReadOnlyList<ListingUnknownValue> UnknownValues => unknown;

    /// <summary>Gets the quality flags raised, in ordinal order.</summary>
    public IReadOnlyList<string> QualityFlags => flags.Order(StringComparer.Ordinal).ToArray();

    /// <summary>Reads the native value at a path of keys under the fields.</summary>
    /// <param name="keys">The keys from the fields' root, such as <c>price</c>, <c>value</c>.</param>
    /// <returns>The value when it is a non-blank string, a number or a boolean; otherwise null.</returns>
    public ListingNativeValue? Native(params string[] keys)
    {
        var node = fields;
        foreach (var key in keys) node = Child(node, key);

        return Value(node, "/fields/" + string.Join('/', keys.Select(Pointer)));
    }

    /// <summary>Reads the first attribute any of the labels names, compared by <see cref="AliasKey"/>.</summary>
    /// <param name="aliases">The labels the site uses for the attribute, in each of its languages.</param>
    /// <returns>The attribute's value, or null when none is present.</returns>
    public ListingNativeValue? Attribute(params string[] aliases)
    {
        foreach (var alias in aliases)
            if (attributes.TryGetValue(AliasKey(alias), out var found)) return found;

        return null;
    }

    /// <summary>Records that a projection path comes from a native value.</summary>
    /// <param name="path">The projection path, such as <c>/unit/rooms</c>.</param>
    /// <param name="input">The native value; nothing is recorded when it is null.</param>
    /// <param name="method">How the value was read, such as <c>sourceField</c>.</param>
    public void Record(string path, ListingNativeValue? input, string method)
    {
        if (input is not null) evidence.Add(new(path, input.Path, input.Raw, method));
    }

    /// <summary>Records a present native value that could not be normalized.</summary>
    /// <param name="path">The projection path it was read for.</param>
    /// <param name="input">The native value; nothing is recorded when it is null.</param>
    /// <param name="reason">Why it was rejected, such as <c>unmappedLabel</c>.</param>
    public void Reject(string path, ListingNativeValue? input, string reason)
    {
        if (input is not null) unknown.Add(new(path, input.Path, input.Raw, reason));
    }

    /// <summary>Raises a quality flag.</summary>
    /// <param name="reason">The flag, such as <c>unconfirmedZeroPrice</c>.</param>
    public void Flag(string reason) => flags.Add(reason);

    /// <summary>Raises a conflict flag and records the conflicting value as evidence.</summary>
    /// <param name="reason">The flag, such as <c>priceAmountConflict</c>.</param>
    /// <param name="path">The projection path in conflict.</param>
    /// <param name="input">The conflicting native value.</param>
    public void Conflict(string reason, string path, ListingNativeValue? input)
    {
        Flag(reason);
        Record(path, input, "conflictingValue");
    }

    /// <summary>Reads a label through a table of choices built with <see cref="Aliases{T}"/>, recording the result.</summary>
    /// <typeparam name="T">The projection enum.</typeparam>
    /// <param name="path">The projection path.</param>
    /// <param name="input">The native label.</param>
    /// <param name="choices">The labels and their values.</param>
    /// <returns>The chosen value, or null when the label is absent or unmapped.</returns>
    public T? Enum<T>(string path, ListingNativeValue? input, IReadOnlyDictionary<string, T> choices) where T : struct
    {
        var selected = Alias(input?.Raw, choices);
        if (selected is null) Reject(path, input, "unmappedLabel");
        else Record(path, input, "sourceLabel");

        return selected;
    }

    /// <summary>Reads a yes-or-no value (<see cref="Boolean"/>), recording the result.</summary>
    /// <param name="path">The projection path.</param>
    /// <param name="input">The native value.</param>
    /// <returns>The value, or null when absent or unreadable.</returns>
    public bool? Bool(string path, ListingNativeValue? input)
    {
        var selected = Boolean(input?.Raw);
        if (selected is null) Reject(path, input, "unmappedLabel");
        else Record(path, input, "sourceField");

        return selected;
    }

    /// <summary>Reads whether the unit is furnished from a yes-or-no value.</summary>
    /// <param name="input">The native value.</param>
    /// <returns>The furnishing, or null when absent or unreadable.</returns>
    public ListingFurnishing? Furnishing(ListingNativeValue? input)
    {
        var path = "/unit/furnishing";
        return Bool(path, input) switch
        {
            true => ListingFurnishing.Furnished,
            false => ListingFurnishing.Unfurnished,
            _ => null,
        };
    }

    /// <summary>Reads a whole count within bounds, such as rooms or a floor.</summary>
    /// <param name="path">The projection path.</param>
    /// <param name="input">The native value.</param>
    /// <param name="min">The lowest count accepted.</param>
    /// <param name="max">The highest count accepted.</param>
    /// <returns>The count, or null when absent, fractional or out of bounds.</returns>
    public short? Count(string path, ListingNativeValue? input, short min, short max)
    {
        var value = Decimal(input?.Raw);

        if (value is not { } number || number < min || number > max || number != decimal.Truncate(number))
        {
            Reject(path, input, "invalidCount");
            return null;
        }

        Record(path, input, "sourceField");
        return (short)number;
    }

    /// <summary>Reads an area in square metres, with or without its unit.</summary>
    /// <param name="path">The projection path.</param>
    /// <param name="input">The native value.</param>
    /// <returns>The area, or null when absent or not positive.</returns>
    public decimal? Area(string path, ListingNativeValue? input)
    {
        if (input is null) return null;

        var value = Decimal(AreaSuffix().Replace(input.Raw, string.Empty));

        if (value is not > 0 or > 9999999999.9999m)
        {
            Reject(path, input, "invalidArea");
            return null;
        }

        Record(path, input, "squareMetres");
        return value;
    }

    /// <summary>Reads a lot area stated in square metres or in sotka (100 m²).</summary>
    /// <param name="input">The native value.</param>
    /// <returns>The area in square metres, or null when absent or its unit is unclear.</returns>
    public decimal? LotArea(ListingNativeValue? input)
    {
        const string path = "/unit/lotAreaM2";

        if (input is null) return null;
        if (AreaSuffix().IsMatch(input.Raw)) return Area(path, input);

        var match = SotkaSuffix().Match(input.Raw);

        if (match.Success && Decimal(input.Raw[..match.Index]) is { } sotka && sotka is > 0 and <= 99999999.9999m)
        {
            Record(path, input, "sotkaToSquareMetres");
            return 100 * sotka;
        }

        Reject(path, input, "ambiguousLotUnit");
        return null;
    }

    /// <summary>Reads a ceiling height in metres, centimetres or millimetres, assuming metres or centimetres by size when no
    /// unit is given.</summary>
    /// <param name="input">The native value.</param>
    /// <returns>The height in metres, or null when absent or implausible.</returns>
    public decimal? Ceiling(ListingNativeValue? input)
    {
        const string path = "/unit/ceilingHeightM";

        if (input is null) return null;

        var match = LengthSuffix().Match(input.Raw);
        var rawUnit = AliasKey(match.Value);
        var number = Decimal(match.Success ? input.Raw[..match.Index] : input.Raw);
        var assumed = !match.Success;
        decimal? metres = rawUnit switch
        {
            "m" or "м" => number,
            "cm" or "см" => number / 100,
            "mm" or "мм" => number / 1000,
            _ when number is >= 2 and <= 6 => number,
            _ when number is >= 200 and <= 600 => number / 100,
            _ => null,
        };

        if (metres is not >= 1.5m or > 15m)
        {
            Reject(path, input, assumed ? "ambiguousCeilingUnit" : "invalidCeilingHeight");
            return null;
        }

        Record(path, input, assumed ? "unitConvention" : "explicitUnits");
        return metres;
    }

    /// <summary>Reads a price amount.</summary>
    /// <param name="path">The projection path.</param>
    /// <param name="input">The native value.</param>
    /// <returns>The amount, or null when absent, negative or unreadable.</returns>
    public decimal? Price(string path, ListingNativeValue? input)
    {
        if (input is null) return null;

        var value = Decimal(input.Raw);

        if (value is not >= 0 or > 99999999999999.999999m)
        {
            Reject(path, input, "invalidPriceAmount");
            return null;
        }

        Record(path, input, "sourceField");
        return value;
    }

    /// <summary>Reads the build year, a range, or an upper bound such as <c>до 1990</c>.</summary>
    /// <param name="built">The year the building was built.</param>
    /// <param name="builtOrHandover">The year it was built or is handed over, read when no build year is given.</param>
    /// <returns>The year, or null when absent or unreadable.</returns>
    public ListingBuildYear? Year(ListingNativeValue? built, ListingNativeValue? builtOrHandover)
    {
        const string path = "/property/buildYear";
        var input = built ?? builtOrHandover;

        if (input is null) return null;

        var text = AliasKey(input.Raw);
        var match = Years().Match(text);

        if (!match.Success || !short.TryParse(match.Groups["from"].Value, out var first) || first is < 1000 or > 2200)
        {
            Reject(path, input, "invalidYear");
            return null;
        }

        var role = built is null ? ListingBuildYearRole.BuiltOrHandover : ListingBuildYearRole.Built;
        var before = match.Groups["before"].Success;
        short? last = before ? (short)(first - 1) : short.TryParse(match.Groups["to"].Value, out short end) ? end : first;

        if (!before && (last < first || last > 2200))
        {
            Reject(path, input, "invalidYearRange");
            return null;
        }

        if (built is not null && builtOrHandover is not null && built.Raw != builtOrHandover.Raw)
            Conflict("buildYearConflict", path, builtOrHandover);
        Record(path, input, before ? "upperBound" : "sourceField");
        return new(before ? null : first, last, role);
    }

    /// <summary>Reads the place: city, district, address and a map point when one is valid.</summary>
    /// <param name="city">The city.</param>
    /// <param name="district">The district.</param>
    /// <param name="address">The address line.</param>
    /// <param name="latitude">The map point's latitude.</param>
    /// <param name="longitude">The map point's longitude.</param>
    /// <returns>The place, or null when none of its parts is present.</returns>
    public ListingPlace? Place(ListingNativeValue? city, ListingNativeValue? district, ListingNativeValue? address,
        ListingNativeValue? latitude, ListingNativeValue? longitude)
    {
        var lat = Decimal(latitude?.Raw);
        var lon = Decimal(longitude?.Raw);
        var hasPoint = lat is >= -90 and <= 90 && lon is >= -180 and <= 180 && (lat != 0 || lon != 0);
        if (hasPoint)
        {
            Record("/place/latitude", latitude, "sourceMapPoint");
            Record("/place/longitude", longitude, "sourceMapPoint");
        }
        else
        {
            Reject("/place/latitude", latitude, "invalidMapPoint");
            Reject("/place/longitude", longitude, "invalidMapPoint");
        }
        Record("/place/city", city, "sourceField");
        Record("/place/district", district, "sourceField");
        Record("/place/address", address, "sourceField");
        return hasPoint || city is not null || district is not null || address is not null
            ? new(city?.Raw, district?.Raw, address?.Raw, hasPoint ? lat : null, hasPoint ? lon : null) : null;
    }

    /// <summary>Flags measurements that contradict each other, such as a floor above the building's floors.</summary>
    /// <param name="unit">The unit as read.</param>
    /// <param name="property">The property kind, when known.</param>
    public void CheckMeasurements(ListingUnit unit, ListingPropertyKind? property)
    {
        if (unit.Floor is { } floor && unit.BuildingFloors is { } floors && floor > floors)
            Flag("floorExceedsBuildingFloors");
        if (unit.TotalAreaM2 is { } area && unit.LivingAreaM2 > area) Flag("livingAreaExceedsTotalArea");
        if (unit.TotalAreaM2 is { } total && unit.LivingAreaM2 + unit.KitchenAreaM2 > total)
            Flag("livingPlusKitchenExceedsTotalArea");
        if (property == ListingPropertyKind.Apartment && unit.TotalAreaM2 > 5000) Flag("implausibleApartmentArea");
    }

    /// <summary>Adds the features a comma-separated label list names, each once per scope, recording each as evidence.</summary>
    /// <param name="results">The features read so far, which numbers each new feature's path.</param>
    /// <param name="input">The native label list.</param>
    /// <param name="scope">The scope of the listed features.</param>
    /// <param name="labels">The labels and their feature codes, built with <see cref="Aliases{T}"/>; a pair of labels with a comma
    /// between them may name one feature.</param>
    public void AddFeatures(List<ListingFeature> results, ListingNativeValue? input, ListingFeatureScope scope,
        IReadOnlyDictionary<string, string> labels)
    {
        ArgumentNullException.ThrowIfNull(results);

        if (input is null) return;

        var tokens = AliasKey(input.Raw).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var missing = false;
        for (int i = 0; i < tokens.Length; i++)
        {
            var pair = i + 1 < tokens.Length ? tokens[i] + ", " + tokens[i + 1] : string.Empty;
            if (labels.TryGetValue(pair, out var code)) i++;
            else if (!labels.TryGetValue(tokens[i], out code))
            {
                missing = true;
                continue;
            }

            if (results.Any(feature => feature.Scope == scope && feature.Code == code)) continue;

            Record($"/features/{results.Count}", input, "sourceLabel");
            results.Add(new(code, scope, true));
        }
        if (missing) Reject("/features", input, "partiallyUnmappedFeatureLabels");
    }

    /// <summary>Reads the offer's price from an amount, a range and a displayed price, checking them against the post's
    /// schema.org offer; it records every source it reads and flags each disagreement.</summary>
    /// <param name="amountValue">The native amount.</param>
    /// <param name="currency">The currency already read, as an ISO code.</param>
    /// <param name="display">The price as displayed, such as <c>500 $</c>.</param>
    /// <param name="minValue">The native lower bound of a range.</param>
    /// <param name="maxValue">The native upper bound of a range.</param>
    /// <returns>The price, or null when no part of it is present.</returns>
    public ListingMoney? Money(ListingNativeValue? amountValue, string? currency, ListingNativeValue? display,
        ListingNativeValue? minValue = null, ListingNativeValue? maxValue = null)
    {
        decimal? amount = Price("/offers/0/price/amount", amountValue);
        decimal? min = Price("/offers/0/price/min", minValue);
        decimal? max = Price("/offers/0/price/max", maxValue);
        if (min is { } low && max is { } high && low > high) Flag("priceRangeReversed");

        var structured = Envelope.Extras.TryGetValue("schemaOrg", out var product) ? Child(product, "offers") : default;
        if (structured.ValueKind == JsonValueKind.Array) structured = structured.EnumerateArray().FirstOrDefault();
        var structuredPrice = Value(Child(structured, "price"), "/post/extras/schemaOrg/offers/price");
        var structuredCurrency = Value(Child(structured, "priceCurrency"), "/post/extras/schemaOrg/offers/priceCurrency");
        if (amount is null) amount = Price("/offers/0/price/amount", structuredPrice);
        else if (Decimal(structuredPrice?.Raw) is { } second && second != amount)
            Conflict("priceAmountConflict", "/offers/0/price/amount", structuredPrice);
        if (currency is null && Currency(structuredCurrency?.Raw) is { } explicitCurrency)
        {
            currency = explicitCurrency;
            Record("/offers/0/price/currency", structuredCurrency, "sourceField");
        }
        else if (currency is not null && Currency(structuredCurrency?.Raw) is { } other && other != currency)
            Conflict("priceCurrencyConflict", "/offers/0/price/currency", structuredCurrency);

        var match = display is null ? Match.Empty : DisplayPrice().Match(display.Raw);
        if (match.Success && Decimal(match.Groups["amount"].Value) is { } visible)
        {
            if (amount is null && min is null && max is null && visible is >= 0 and <= 99999999999999.999999m)
            {
                amount = visible;
                Record("/offers/0/price/amount", display, "displayPrice");
            }
            else if (amount is not null && visible != amount)
                Conflict("priceAmountConflict", "/offers/0/price/amount", display);
            var displayCurrency = Currency(match.Groups["currency"].Value);
            if (currency is null && displayCurrency is not null)
            {
                currency = displayCurrency;
                Record("/offers/0/price/currency", display, "displayPrice");
            }
            else if (currency is not null && displayCurrency is not null && currency != displayCurrency)
                Conflict("priceCurrencyConflict", "/offers/0/price/currency", display);
        }
        if (display is not null) Record("/offers/0/price/raw", display, "sourceField");
        if (currency is null && amount is not null && display is not null)
            Reject("/offers/0/price/currency", display, "unresolvedCurrency");

        return amount is not null || min is not null || max is not null || display is not null
            ? new(amount, currency, display?.Raw, min, max) : null;
    }

    /// <summary>Reads the period a rent price covers, such as <c>month</c> or <c>сутки</c>.</summary>
    /// <param name="stated">The native period.</param>
    /// <returns>The period, or null when absent or unmapped.</returns>
    public ListingPeriod? Period(ListingNativeValue? stated) => Enum("/offers/0/period", stated, Periods);

    /// <summary>Reads an ISO currency code from a code or a sign, such as <c>usd</c>, <c>$</c>, <c>сум</c> or the conventional
    /// units <c>у.е.</c> (also <c>у. е.</c>, <c>уе</c>, <c>y.e.</c>, <c>ue</c>, <c>uye</c>), which Tashkent listings use for US
    /// dollars; a trailing dot is ignored.</summary>
    /// <param name="raw">The native currency.</param>
    /// <returns>The code, or null when unknown.</returns>
    public static string? Currency(string? raw)
    {
        string key = AliasKey(raw).TrimEnd('.');

        return key switch
        {
            "usd" or "$" => "USD",
            "uzs" or "so'm" or "som" or "сум" or "сўм" => "UZS",
            "eur" or "€" => "EUR",
            "rub" or "₽" => "RUB",
            "kzt" or "₸" => "KZT",
            _ => ConventionalUnits().IsMatch(key) ? "USD" : null,
        };
    }

    /// <summary>Reads a yes-or-no value in English, Russian or Uzbek.</summary>
    /// <param name="value">The native value.</param>
    /// <returns>The value, or null when unreadable.</returns>
    public static bool? Boolean(string? value) => AliasKey(value) switch
    {
        "true" or "да" or "ha" => true,
        "false" or "нет" or "yo'q" => false,
        _ => null,
    };

    /// <summary>Normalizes a label for comparison: trimmed, lowercased, single-spaced, <c>ё</c> as <c>е</c> and every
    /// apostrophe as <c>'</c>.</summary>
    /// <param name="value">The label.</param>
    /// <returns>The normalized label; empty for null.</returns>
    public static string AliasKey(string? value) => Whitespace().Replace((value ?? string.Empty).Trim().ToLowerInvariant(), " ")
        .Replace('ё', 'е').Replace('’', '\'').Replace('‘', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'');

    /// <summary>Builds a table of labels and their values, keyed by <see cref="AliasKey"/>.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="entries">The native labels and their values.</param>
    /// <returns>The table.</returns>
    public static IReadOnlyDictionary<string, T> Aliases<T>(params (string Native, T Value)[] entries) =>
        entries.ToDictionary(entry => AliasKey(entry.Native), entry => entry.Value, StringComparer.Ordinal);

    /// <summary>Looks a label up in a table built with <see cref="Aliases{T}"/>.</summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="value">The native label.</param>
    /// <param name="choices">The table.</param>
    /// <returns>The value, or null when the label is absent or unmapped.</returns>
    public static T? Alias<T>(string? value, IReadOnlyDictionary<string, T> choices) where T : struct =>
        choices.TryGetValue(AliasKey(value), out var result) ? result : null;

    private static readonly IReadOnlyDictionary<string, ListingPeriod> Periods = Aliases(
        ("month", ListingPeriod.Month), ("месяц", ListingPeriod.Month), ("oyiga", ListingPeriod.Month),
        ("day", ListingPeriod.Day), ("сутки", ListingPeriod.Day), ("kuniga", ListingPeriod.Day),
        ("night", ListingPeriod.Night), ("week", ListingPeriod.Week), ("hour", ListingPeriod.Hour), ("year", ListingPeriod.Year));

    private static Dictionary<string, ListingNativeValue> ReadAttributes(JsonElement fields)
    {
        var attributes = new Dictionary<string, ListingNativeValue>(StringComparer.Ordinal);
        var node = Child(fields, "attributes");

        if (node.ValueKind != JsonValueKind.Object) return attributes;

        foreach (var item in node.EnumerateObject())
            if (Value(item.Value, "/fields/attributes/" + Pointer(item.Name)) is { } value)
                attributes.TryAdd(AliasKey(item.Name), value);

        return attributes;
    }

    private static JsonElement Child(JsonElement node, string key) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(key, out var value) ? value : default;

    private static ListingNativeValue? Value(JsonElement element, string path) => element.ValueKind switch
    {
        JsonValueKind.String when !string.IsNullOrWhiteSpace(element.GetString()) => new(element.GetString()!, path),
        JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => new(element.GetRawText(), path),
        _ => null,
    };

    private static string Pointer(string segment) => segment.Replace("~", "~0", StringComparison.Ordinal).Replace("/", "~1", StringComparison.Ordinal);

    private static decimal? Decimal(string? raw)
    {
        var value = raw?.Trim() ?? string.Empty;

        if (!Quantity().IsMatch(value)) return null;

        var cleaned = Whitespace().Replace(value, string.Empty).Replace(',', '.');
        return decimal.TryParse(cleaned, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^[+-]?(?:\d{1,3}(?:\s\d{3})+|\d+)(?:[.,]\d+)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Quantity();

    [GeneratedRegex(@"^\s*(?<amount>[+-]?(?:\d{1,3}(?:\s\d{3})+|\d+)(?:[.,]\d+)?)\s*(?<currency>\$|€|₽|₸|[^\d/]+)?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex DisplayPrice();

    [GeneratedRegex(@"\s*(?:м[²2]|m[²2]|кв\.\s*м|kv\.?\s*m)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AreaSuffix();

    [GeneratedRegex(@"\s*(?:соток|сотка|сотки|sotix|sotka)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SotkaSuffix();

    [GeneratedRegex(@"\s*(?:[cс][mм]|[mм][mм]|[mм])\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LengthSuffix();

    [GeneratedRegex(@"^(?:(?<before>старше|до)\s+)?(?<from>\d{4})(?:\s*[-–—]\s*(?<to>\d{4}))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Years();

    [GeneratedRegex(@"^(?:[уyu]\.?\s?[еe]|uye)$", RegexOptions.CultureInvariant)]
    private static partial Regex ConventionalUnits();
}
