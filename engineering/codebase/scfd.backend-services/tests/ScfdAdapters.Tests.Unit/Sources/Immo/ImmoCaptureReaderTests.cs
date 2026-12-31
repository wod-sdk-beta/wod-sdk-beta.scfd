using System.Globalization;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Immo;

namespace ScfdAdapters.Tests.Unit.Sources.Immo;

// Synthetic fixtures shaped like immo.uz pages probed 2026-11-27: a Nuxt window.__NUXT__ state plus JSON-LD.
public sealed class ImmoCaptureReaderTests
{
    private const string Complex = "https://immo.uz/novostroyki/zhk-oz-makon__109";
    private readonly ImmoCaptureReader _reader = new();

    [Fact]
    public async Task ReadAsync_ShouldCaptureTashkentApartmentsAndFollowTheNextPage_WhenPageIsACatalog()
    {
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ApartmentCatalog,
            Apartments(page: 1, next: true, ApartmentItem, MinimalItem("101", "tashkent"), ApartmentItem,
                MinimalItem("102", "samarkandskaya-oblast"))));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Captures.Select(capture => capture.ExternalKey).Should().Equal("apartment:100", "apartment:101");
        read.Discovered.Should().Equal(new DiscoveredUrl { Url = ImmoSourceAdapter.ApartmentCatalog + "?page=2", IsListing = true });
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverNothing_WhenApartmentCatalogPageIsTheLast()
    {
        string last = ImmoSourceAdapter.ApartmentCatalog + "?page=43";
        var result = await _reader.ReadAsync(Page(last, Apartments(page: 43, next: false, MinimalItem("301", "tashkent"))));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Captures.Should().ContainSingle().Which.ExternalKey.Should().Be("apartment:301");
        read.Discovered.Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru?page=3", 2, "\\u002Ftashkent\\u002Fkupit-kvartiru?page=3")]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru?page=2", 2, "\\u002Ftashkent\\u002Fkupit-kvartiru")]
    public async Task ReadAsync_ShouldFail_WhenCatalogIsNotTheRequestedPage(
        string url,
        int page,
        string renderedPath)
    {
        string html = Apartments(page, next: true, MinimalItem("201", "tashkent"))
            .Replace("path:\"" + Escaped(PathOf(page)) + "\"", "path:\"" + renderedPath + "\"", StringComparison.Ordinal);
        var result = await _reader.ReadAsync(Page(url, html));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldReadEveryStructuredField_WhenCatalogHoldsAnApartment()
    {
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ApartmentCatalog, Apartments(page: 1, next: false, ApartmentItem)));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures
            .Should().ContainSingle().Subject;
        const string url = "https://immo.uz/tashkent/kupit-kvartiru/67-m2-3-komn-kvartira-5-10-1__100";
        capture.ExternalKey.Should().Be("apartment:100");
        capture.Url.Should().Be(url);
        capture.OriginKey.Should().Be("immo.uz:apartment:100");
        capture.RequestUrl.Should().Be(ImmoSourceAdapter.ApartmentCatalog);
        capture.Locale.Should().Be("ru");
        capture.PublishedAtUtc.Should().BeNull();
        capture.Warnings.Should().Equal("publication_time_unresolved");
        capture.Media.Select(media => media.Url).Should().Equal(
            "https://main.immo.uz/uploads/offers/aa/main.jpeg", "https://main.immo.uz/uploads/offers/bb/one.jpeg",
            "https://main.immo.uz/uploads/products/two.jpg");

        var product = capture.Structured[0];
        product.GetProperty("@type").GetString().Should().Be("Product");
        product.GetProperty("offers").GetProperty("price").GetDecimal().Should().Be(129000m);
        product.GetProperty("offers").GetProperty("priceCurrency").GetString().Should().Be("USD");
        product.GetProperty("location").GetProperty("geo").GetProperty("latitude").GetDecimal().Should().Be(41.3056156m);

        var envelope = capture.Structured[1].GetProperty("sourceFields");
        envelope.GetProperty("schema").GetString().Should().Be("immo.ad.v1");
        envelope.GetProperty("parserVersion").GetString().Should().Be("immo-nuxt@1");
        var fields = envelope.GetProperty("fields");
        fields.GetProperty("type").GetString().Should().Be("apartment");
        fields.GetProperty("externalId").GetString().Should().Be("100");
        fields.GetProperty("url").GetString().Should().Be(url);
        fields.GetProperty("slug").GetString().Should().Be("67-m2-3-komn-kvartira-5-10-1");
        fields.GetProperty("localeType").GetString().Should().Be("ru");
        fields.GetProperty("title").GetString().Should().Be("67 м², 3-комн. квартира, 5/10");
        fields.GetProperty("titleUz").GetString().Should().Be("67 m², 3-xonali kvartira, 5/10");
        fields.GetProperty("description").GetString().Should().Be("Synthetic description.\nЕвроремонт");
        fields.GetProperty("descriptionUz").GetString().Should().Be("Sintetik tavsif.");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(129000m);
        fields.GetProperty("pricePerSquareMetre").GetDecimal().Should().Be(1925m);
        fields.GetProperty("minPrice").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("currencyLabel").GetString().Should().Be("y.e.");
        fields.GetProperty("currencyType").GetString().Should().Be("USD");
        fields.GetProperty("isPriceFrom").GetBoolean().Should().BeFalse();
        fields.GetProperty("hasMortgage").GetBoolean().Should().BeTrue();
        fields.GetProperty("availability").GetString().Should().Be("in_stock");
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(67m);
        fields.GetProperty("roomCount").GetInt32().Should().Be(3);
        fields.GetProperty("floor").GetInt32().Should().Be(5);
        fields.GetProperty("buildingFloors").GetInt32().Should().Be(10);
        fields.GetProperty("updatedText").GetString().Should().Be("вчера");
        fields.GetProperty("complexId").GetString().Should().Be("255");
        fields.GetProperty("complexSlug").GetString().Should().Be("new-life");
        fields.GetProperty("complexName").GetString().Should().Be("New Life");
        fields.GetProperty("complexUrl").GetString().Should().Be("https://immo.uz/novostroyki/zhk-new-life__255");
        fields.GetProperty("handoverText").GetString().Should().Be("Сдан, 2021 г.");
        fields.GetProperty("sellerId").GetString().Should().Be("10");
        fields.GetProperty("sellerSlug").GetString().Should().Be("sinov-agency");
        fields.GetProperty("sellerType").GetString().Should().Be("realtor");
        fields.GetProperty("sellerTypeLabel").GetString().Should().Be("Риэлтор");
        fields.GetProperty("developerName").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("hasPhone").GetBoolean().Should().BeTrue();
        fields.GetProperty("regionSlug").GetString().Should().Be("tashkent");
        fields.GetProperty("city").GetString().Should().Be("г. Ташкент");
        fields.GetProperty("district").GetString().Should().Be("Яшнабадский район");
        fields.GetProperty("districtUz").GetString().Should().Be("Yashnobod tumani");
        fields.GetProperty("address").GetString().Should().Be("ул. Синтетическая");
        fields.GetProperty("addressUz").GetString().Should().Be("Sintetik ko'chasi");
        fields.GetProperty("landmark").GetString().Should().Be("Синтетический ориентир");
        fields.GetProperty("latitude").GetDecimal().Should().Be(41.3056156m);
        fields.GetProperty("longitude").GetDecimal().Should().Be(69.3282258m);
        fields.GetProperty("mapImageUrl").GetString().Should().Be("https://main.immo.uz/uploads/product_addresses/map.webp");
        var metro = fields.GetProperty("metros").EnumerateArray().Should().ContainSingle().Subject;
        metro.GetProperty("slug").GetString().Should().Be("dustlik");
        metro.GetProperty("distanceMetres").GetInt32().Should().Be(4800);
        metro.GetProperty("lineNumber").GetInt32().Should().Be(1);
        metro.GetProperty("lineName").GetString().Should().Be("Узбекистанская линия");
        fields.GetProperty("layouts").GetArrayLength().Should().Be(0);
        fields.GetProperty("imageUrls").GetArrayLength().Should().Be(3);
        fields.GetProperty("attributes").GetProperty("property.energy_class").GetString().Should().Be("B");
        envelope.GetRawText().Should().NotContain("998000000000").And.NotContain("Sinov Agency");

        using var projection = JsonDocument.Parse(capture.ContentProjection);
        projection.RootElement.GetProperty("fields").GetProperty("updatedText").ValueKind.Should().Be(JsonValueKind.Null);
        projection.RootElement.GetProperty("fields").GetProperty("roomCount").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task ReadAsync_ShouldKeepPriceNullWithAWarning_WhenApartmentPriceIsZero()
    {
        string item = ApartmentItem.Replace("price:129000,price_per_meter:1925", "price:0,price_per_meter:0", StringComparison.Ordinal);
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ApartmentCatalog, Apartments(page: 1, next: false, item)));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("priceAmount").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("pricePerSquareMetre").ValueKind.Should().Be(JsonValueKind.Null);
        capture.Structured[0].GetProperty("offers").GetProperty("price").ValueKind.Should().Be(JsonValueKind.Null);
        capture.Warnings.Should().Contain(["price_zero_placeholder:priceAmount", "price_zero_placeholder:pricePerSquareMetre"]);
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverComplexesAndNextPage_WhenPageIsAComplexCatalog()
    {
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ComplexCatalog, Complexes(page: 1, next: true)));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Captures.Should().BeEmpty();
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = Complex, ExternalKey = "complex:109", Title = "O'z Makon" },
            new DiscoveredUrl { Url = "https://immo.uz/novostroyki/zhk-musaffo__343", ExternalKey = "complex:343", Title = "Musaffo" },
            new DiscoveredUrl { Url = ImmoSourceAdapter.ComplexCatalog + "?page=2", IsListing = true });
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverNoNextPage_WhenComplexCatalogPageIsTheLast()
    {
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ComplexCatalog + "?page=58", Complexes(page: 58, next: false)));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().NotContain(target => target.IsListing);
        read.Discovered.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReadAsync_ShouldReadLayoutsOffersAndPromotions_WhenPageIsAComplex()
    {
        var result = await _reader.ReadAsync(Page(Complex, ComplexPage));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures
            .Should().ContainSingle().Subject;
        capture.ExternalKey.Should().Be("complex:109");
        capture.Url.Should().Be(Complex);
        capture.OriginKey.Should().Be("immo.uz:complex:109");
        capture.Warnings.Should().Equal("publication_time_unresolved");
        capture.Media.Select(media => media.Url).Should().Equal(
            "https://main.immo.uz/uploads/products/main.webp", "https://main.immo.uz/uploads/products/facade.jpg",
            "https://main.immo.uz/uploads/products/yard.jpg");

        var offer = capture.Structured[0].GetProperty("offers");
        offer.GetProperty("@type").GetString().Should().Be("AggregateOffer");
        offer.GetProperty("lowPrice").GetDecimal().Should().Be(60004m);
        offer.GetProperty("highPrice").GetDecimal().Should().Be(111000m);
        offer.GetProperty("offerCount").GetInt32().Should().Be(2);

        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("type").GetString().Should().Be("complex");
        fields.GetProperty("externalId").GetString().Should().Be("109");
        fields.GetProperty("slug").GetString().Should().Be("oz-makon");
        fields.GetProperty("title").GetString().Should().Be("O'z Makon");
        fields.GetProperty("description").GetString().Should().Be("Synthetic complex.\n\nИнфраструктура\n\nШкола рядом.\nПарк рядом.");
        fields.GetProperty("descriptionUz").GetString().Should().Be("Sintetik majmua.");
        fields.GetProperty("priceAmount").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("minPrice").GetDecimal().Should().Be(60004m);
        fields.GetProperty("maxPrice").GetDecimal().Should().Be(111000m);
        fields.GetProperty("minPricePerSquareMetre").GetDecimal().Should().Be(1648m);
        fields.GetProperty("maxPricePerSquareMetre").GetDecimal().Should().Be(2586m);
        fields.GetProperty("currencyType").GetString().Should().Be("USD");
        fields.GetProperty("handoverText").GetString().Should().Be("Строится до 3 кв. 2027 г.");
        fields.GetProperty("handoverDate").GetString().Should().Be("2027-07-01");
        fields.GetProperty("className").GetString().Should().Be("Бизнес");
        fields.GetProperty("sellerId").GetString().Should().Be("4");
        fields.GetProperty("sellerLogoUrl").GetString().Should().Be("https://main.immo.uz/uploads/organizations_logo/logo.png");
        fields.GetProperty("developerName").GetString().Should().Be("Golden House");
        fields.GetProperty("developerFinishedProjects").GetInt32().Should().Be(18);
        fields.GetProperty("developerInProgressProjects").GetInt32().Should().Be(11);
        fields.GetProperty("hasPhone").GetBoolean().Should().BeTrue();
        fields.GetProperty("district").GetString().Should().Be("Мирабадский район");

        var layouts = fields.GetProperty("layouts").EnumerateArray().ToArray();
        layouts.Should().HaveCount(2);
        layouts[0].GetProperty("name").GetString().Should().Be("1 комнатные");
        layouts[0].GetProperty("roomCount").GetInt32().Should().Be(1);
        layouts[0].GetProperty("offerCountText").GetString().Should().Be("2 предложения");
        layouts[0].GetProperty("priceRangeText").GetString().Should().Be("от 60 004 у.е. до 65 000 у.е.");
        layouts[0].GetProperty("lowPrice").GetDecimal().Should().Be(60004m);
        layouts[0].GetProperty("highPrice").GetDecimal().Should().Be(65000m);
        layouts[0].GetProperty("minAreaSquareMetres").GetDecimal().Should().Be(36.41m);
        layouts[1].GetProperty("roomCount").GetInt32().Should().Be(2);

        var offers = fields.GetProperty("offers").EnumerateArray().ToArray();
        offers.Select(item => item.GetProperty("id").GetString()).Should().Equal("298468", "298467");
        offers[0].GetProperty("priceAmount").GetDecimal().Should().Be(60004m);
        offers[0].GetProperty("isPriceFrom").GetBoolean().Should().BeTrue();
        offers[0].GetProperty("areaSquareMetres").GetDecimal().Should().Be(36.4m);
        offers[0].GetProperty("floorText").GetString().Should().Be("2-16");
        offers[0].GetProperty("buildingFloors").GetInt32().Should().Be(16);
        offers[1].GetProperty("floorText").GetString().Should().Be("5");
        fields.GetProperty("offerCount").GetInt32().Should().Be(2);

        var promotion = fields.GetProperty("promotions").EnumerateArray().Should().ContainSingle().Subject;
        promotion.GetProperty("type").GetString().Should().Be("mortgage");
        promotion.GetProperty("announcement").GetString().Should().Be("Гибридная ипотека на 15 лет");

        fields.GetProperty("wallMaterial").GetString().Should().Be("Газоблок");
        fields.GetProperty("finishing").GetString().Should().Be("Чистовая отделка");
        fields.GetProperty("ceilingHeightText").GetString().Should().Be("от 3 м");
        fields.GetProperty("siteAreaText").GetString().Should().Be("0.2 га");
        fields.GetProperty("floorsText").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("housingCount").GetInt32().Should().Be(9);
        fields.GetProperty("hasUndergroundParking").GetBoolean().Should().BeTrue();
        fields.GetProperty("hasSecurity").GetBoolean().Should().BeFalse();
        fields.GetProperty("hasCommercialRoom").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("jsonLdLowPrice").GetDecimal().Should().Be(60004m);
        fields.GetProperty("jsonLdHighPrice").GetDecimal().Should().Be(111000m);
        fields.GetProperty("jsonLdOfferCount").GetInt32().Should().Be(1);
        fields.GetProperty("jsonLdPriceCurrency").GetString().Should().Be("UZS");
        fields.GetProperty("jsonLdPriceValidUntil").GetDateTimeOffset().Should().Be(new DateTimeOffset(2027, 12, 30, 0, 0, 0, TimeSpan.Zero));
        var attributes = fields.GetProperty("attributes");
        attributes.GetProperty("Класс ЖК").GetString().Should().Be("Бизнес");
        attributes.GetProperty("Количество корпусов").GetString().Should().Be("9");
        attributes.GetProperty("property.energy_rating").GetString().Should().Be("A");
        capture.Structured[1].GetRawText().Should().NotContain("998000000001").And.NotContain("Mahal");
    }

    [Fact]
    public async Task ReadAsync_ShouldReadTimeAsTashkentTime_WhenOffsetIsMissing()
    {
        var result = await _reader.ReadAsync(Page(Complex,
            ComplexPage.Replace("2027-12-30T00:00:00.000Z", "2027-12-30T05:00:00", StringComparison.Ordinal)));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        capture.Structured[1].GetProperty("sourceFields").GetProperty("fields").GetProperty("jsonLdPriceValidUntil").GetDateTimeOffset()
            .Should().Be(new DateTimeOffset(2027, 12, 30, 0, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public async Task ReadAsync_ShouldKeepPricesNullWithWarnings_WhenComplexPricesAreZero()
    {
        string html = ComplexPage
            .Replace("min_price:60004,", "min_price:0,", StringComparison.Ordinal)
            .Replace("\"lowPrice\": 60004", "\"lowPrice\": 0", StringComparison.Ordinal)
            .Replace("от 60 004 у.е. до 65 000 у.е.", "от 0 у.е. до 0 у.е.", StringComparison.Ordinal);
        var result = await _reader.ReadAsync(Page(Complex, html));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("minPrice").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("maxPrice").GetDecimal().Should().Be(111000m);
        fields.GetProperty("jsonLdLowPrice").ValueKind.Should().Be(JsonValueKind.Null);
        var layout = fields.GetProperty("layouts")[0];
        layout.GetProperty("lowPrice").ValueKind.Should().Be(JsonValueKind.Null);
        layout.GetProperty("highPrice").ValueKind.Should().Be(JsonValueKind.Null);
        capture.Structured[0].GetProperty("offers").GetProperty("lowPrice").ValueKind.Should().Be(JsonValueKind.Null);
        capture.Warnings.Should().Contain(["price_zero_placeholder:minPrice", "price_zero_placeholder:jsonLdLowPrice",
            "price_zero_placeholder:layouts.lowPrice", "price_zero_placeholder:layouts.highPrice"]);
        capture.Structured[1].GetRawText().Should().NotContain("\"minPrice\":0");
    }

    [Theory]
    [InlineData("\"tashkent\",region_name", "\"samarkandskaya-oblast\",region_name")]
    [InlineData("path:\"\\u002Fnovostroyki\\u002Fzhk-oz-makon__109\"", "path:\"\\u002Fnovostroyki\\u002Fzhk-oz-makon__110\"")]
    [InlineData("{data:{id:109,", "{data:{id:110,")]
    public async Task ReadAsync_ShouldFail_WhenComplexIsOutsideTheRequestedTashkentPage(string published, string replacement)
    {
        var result = await _reader.ReadAsync(Page(Complex, ComplexPage.Replace(published, replacement, StringComparison.Ordinal)));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Theory]
    [InlineData("return {", "alert(1);return {")]
    [InlineData("once:new Set([])", "once:new Function(\"x\")")]
    [InlineData("serverRendered:b", "serverRendered:b()")]
    public async Task ReadAsync_ShouldFail_WhenStateScriptIsMoreThanLiterals(string published, string replacement)
    {
        string html = Apartments(page: 1, next: false, ApartmentItem).Replace(published, replacement, StringComparison.Ordinal);
        var result = await _reader.ReadAsync(Page(ImmoSourceAdapter.ApartmentCatalog, html));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public void JsonSchema_ShouldNameEveryEnvelopeFieldAsRequired()
    {
        var schema = ImmoSourceFields.JsonSchema;
        var properties = schema.GetProperty("properties");
        properties.GetProperty("schema").GetProperty("const").GetString().Should().Be(ImmoSourceFields.Schema);
        var fields = properties.GetProperty("fields");
        var names = fields.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        fields.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().BeEquivalentTo(names);
        names.Should().Contain(["type", "priceAmount", "minPrice", "layouts", "offers", "promotions", "imageUrls", "attributes"]);
        fields.GetProperty("properties").GetProperty("imageUrls").GetProperty("maxItems").GetInt32().Should().Be(30);
        fields.GetProperty("properties").GetProperty("priceAmount").GetProperty("exclusiveMinimum").GetInt32().Should().Be(0);
    }

    [Theory]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru", true)]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru?page=2", true)]
    [InlineData("https://immo.uz/tashkent/novostroyki?page=58", true)]
    [InlineData("https://immo.uz/novostroyki/zhk-oz-makon__109", true)]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru/67-m2-3-komn-kvartira-5-10-52__1455868", false)]
    [InlineData("https://immo.uz/tashkent/kupit-kvartiru?sortBy=price", false)]
    [InlineData("https://immo.uz/tashkent/novostroyki?deadline=sdan", false)]
    [InlineData("https://immo.uz/novostroyki/zhk-best-location__500", false)]
    [InlineData("https://immo.uz/novostroyki/zastroyshik-golden-house__4", false)]
    [InlineData("https://immo.uz/uz/tashkent/kupit-kvartiru", false)]
    [InlineData("https://immo.uz/api/v1/apartments?page=1", false)]
    [InlineData("https://example.org/tashkent/kupit-kvartiru", false)]
    public void IsAllowed_ShouldAllowOnlyTheTwoCatalogsAndComplexPages(string url, bool allowed)
    {
        _reader.IsAllowed(new Uri(url)).Should().Be(allowed);
    }

    private static FetchedDocument Page(string url, string html)
    {
        var address = new Uri(url);
        return new()
        {
            RequestUrl = address, FinalUrl = address, Body = Encoding.UTF8.GetBytes(html),
            StatusCode = 200, ContentType = "text/html;charset=utf-8", FetchedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }

    private static string PathOf(int page)
    {
        return page > 1 ? "/tashkent/kupit-kvartiru?page=" + page.ToString(CultureInfo.InvariantCulture) : "/tashkent/kupit-kvartiru";
    }

    // The live state writes every "/" in a string as \u002F.
    private static string Escaped(string path)
    {
        return path.Replace("/", "\\u002F", StringComparison.Ordinal);
    }

    private static string Apartments(
        int page,
        bool next,
        params string[] items)
    {
        string number = page.ToString(CultureInfo.InvariantCulture);
        return ApartmentCatalogPage
            .Replace("@PATH@", Escaped(PathOf(page)), StringComparison.Ordinal)
            .Replace("@PAGE@", number, StringComparison.Ordinal)
            .Replace("@NEXT@", next ? "\"https:\\u002F\\u002Fmain.immo.uz\\u002Fapi\\u002Fv1\\u002Fapartments?page=" + (page + 1) + "\"" : "null",
                StringComparison.Ordinal)
            .Replace("@ITEMS@", string.Join(",", items), StringComparison.Ordinal);
    }

    private static string MinimalItem(string id, string region)
    {
        return "{id:" + id + ",slug:\"40-m2-1-komn-kvartira-2-9-" + id + "\",name:\"40 м², 1-комн. квартира, 2\\u002F9\",price:50000,"
            + "currency:e,organization:{id:11,type:{slug:\"realtor\"},phones:[]},location:{slug:\"" + region + "\"},metros:[]}";
    }

    private static string Complexes(int page, bool next)
    {
        string number = page.ToString(CultureInfo.InvariantCulture);
        return ComplexCatalogPage
            .Replace("@PATH@", Escaped(page > 1 ? "/tashkent/novostroyki?page=" + number : "/tashkent/novostroyki"), StringComparison.Ordinal)
            .Replace("@PAGE@", number, StringComparison.Ordinal)
            .Replace("@NEXT@", next ? "\"https:\\u002F\\u002Fmain.immo.uz\\u002Fapi\\u002Fv1\\u002Fbuildings?page=" + (page + 1) + "\"" : "null",
                StringComparison.Ordinal);
    }

    private const string ApartmentItem = """
        {id:100,slug:"67-m2-3-komn-kvartira-5-10-1",slug_id:"67-m2-3-komn-kvartira-5-10-1__100",
         name:"67 м², 3-комн. квартира, 5\u002F10",name_ru:"67 м², 3-комн. квартира, 5\u002F10",name_uz:"67 m², 3-xonali kvartira, 5\u002F10",
         description:"Synthetic description.\nЕвроремонт",description_ru:"Synthetic description.\nЕвроремонт",description_uz:"Sintetik tavsif.",
         image:"offers\u002Faa\u002Fmain.jpeg",images:["offers\u002Fbb\u002Fone.jpeg","products\u002Ftwo.jpg","offers\u002Faa\u002Fmain.jpeg","https:\u002F\u002Fexample.org\u002Fx.jpg"],
         preview:"previews\u002Foffers\u002Faa\u002Fmain.webp",previews:["previews\u002Foffers\u002Fbb\u002Fone.webp"],
         price:129000,price_per_meter:1925,currency:e,currency_ru:e,currency_uz:e,is_price_from:c,has_mortgage:b,availability:"in_stock",
         updated_at:"вчера",updated_at_ru:"вчера",updated_at_uz:"kecha",
         product:{id:255,slug:"new-life",name:"New Life",name_ru:"New Life",name_uz:"New Life",rental_period:"Сдан, 2021 г.",rental_period_ru:"Сдан, 2021 г.",rental_period_uz:"Topshirilgan, 2021 y."},
         organization:{id:10,slug:"sinov-agency",slug_id:"sinov-agency__10",name:"Sinov Agency",logo:null,phones:["+998000000000"],
           type:{value:1,slug:"realtor",label:"Риэлтор",label_ru:"Риэлтор",label_uz:"Rieltor"}},
         location:{slug:"tashkent",region_name_ru:"г. Ташкент",region_name_uz:"Toshkent sh.",district_name_ru:"Яшнабадский район",
           district_name_uz:"Yashnobod tumani",address_ru:"ул. Синтетическая",address_uz:"Sintetik ko'chasi",landmark_ru:"Синтетический ориентир",
           latitude:"41.3056156",longitude:"69.3282258",map_image:"product_addresses\u002Fmap.webp",region_name:"г. Ташкент",
           district_name:"Яшнабадский район",address:"ул. Синтетическая",landmark:"Синтетический ориентир"},
         metros:[{id:11,slug:"dustlik",name:"Дустлик",name_ru:"Дустлик",name_uz:"Do'stlik",distance:4800,
           line:{value:1,label:"Узбекистанская линия",label_ru:"Узбекистанская линия",label_uz:"O'zbekiston yo'li",color:"#0064af"}}],
         energy_class:"B"}
        """;

    private const string ApartmentCatalogPage = """
        <!DOCTYPE html><html  lang="ru"><head><title>Купить квартиру в Ташкенте</title>
        <link rel="canonical" href="https://immo.uz/tashkent/kupit-kvartiru">
        <script type="application/ld+json" id="schema-org-graph">{"@context":"https://schema.org","@graph":[
          {"@id":"https://immo.uz/tashkent/kupit-kvartiru/#product","@type":"Product","name":"Купить квартиру в Ташкенте",
           "offers":{"@type":"AggregateOffer","priceCurrency":"UZS","lowPrice":41000,"highPrice":1000000,"offerCount":845}}]}</script>
        </head><body><div id="__nuxt"><div class="relative flex cursor-pointer"><a href="/novostroyki/zhk-new-life__255">ЖК «New Life»</a></div>
        <a href="/tashkent/kupit-kvartiru?page=2">2</a></div>
        <script>window.__NUXT__=(function(a,b,c,d,e,f){d[0]={id:a,slug:"tashkent",name:"г. Ташкент",is_top:b};return {data:{GP3cE7egtb:{data:d},K0NF1wT2kU:{data:f},
        NUcnlMhYx7:{data:[@ITEMS@],
          links:{first:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fapartments?page=1",last:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fapartments?page=43",prev:f,next:@NEXT@},
          meta:{current_page:@PAGE@,from:1,last_page:43,links:[{url:f,label:"&laquo; Previous",active:c}],path:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fapartments",per_page:20,to:20,total:845}}},
        state:{"$snuxt-i18n-meta":{},"$sflats-results-count-state":845,"$sloading-state":c},once:new Set([]),_errors:{},serverRendered:b,path:"@PATH@",
        pinia:{flatsFilter:{filter:{page:@PAGE@,deal_type:"kupit",location:"tashkent"}}},
        config:{public:{filesBaseUrl:"https:\u002F\u002Fmain.immo.uz\u002Fuploads\u002F"}}}}(14,true,false,Array(1),"y.e.",null));</script>
        </body></html>
        """;

    private const string ComplexCatalogPage = """
        <!DOCTYPE html><html  lang="ru"><head><link rel="canonical" href="https://immo.uz/tashkent/novostroyki"></head>
        <body><div id="__nuxt"><a href="/novostroyki/zhk-oz-makon__109">O'z Makon</a><a href="/tashkent/novostroyki?page=2">2</a></div>
        <script>window.__NUXT__=(function(a,b,c,d){return {data:{"\u002Ftashkent\u002Fnovostroyki":{data:[
          {id:109,slug:"oz-makon",slug_id:"oz-makon__109",name:"O'z Makon",name_ru:"O'z Makon",name_uz:"O'z Makon",min_price:60004.48,currency:a,
           class_name:"Бизнес",organization:{id:4,slug:"golden-house",name:"Golden House",phones:["+998000000001"],type:{value:3,slug:"builder"}},
           location:{slug:"tashkent",district_name:"Мирабадский район"},metros:[],
           apartments:[{name:"1-комн.",min_price:60004.48,max_price:75000,min_area:29,max_area:36.41}]},
          {id:343,slug:"musaffo",slug_id:"musaffo__343",name:"Musaffo",min_price:0,currency:a,location:{slug:"tashkent"}},
          {id:109,slug:"oz-makon",slug_id:"oz-makon__109",name:"O'z Makon",location:{slug:"tashkent"}},
          {id:500,slug:"best-location",slug_id:"best-location__500",name:"Best Location",location:{slug:"tashkent"}},
          {id:600,slug:"samarqand-city",slug_id:"samarqand-city__600",name:"Samarqand City",location:{slug:"samarkandskaya-oblast"}}],
          links:{first:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fbuildings?page=1",prev:c,next:@NEXT@},
          meta:{current_page:@PAGE@,from:1,last_page:58,path:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fbuildings",per_page:10,to:10,total:578}}},
        state:{"$sbuildings-loading-state":d},once:new Set([]),_errors:{},serverRendered:b,path:"@PATH@",pinia:{}}}("y.e.",true,null,false));</script>
        </body></html>
        """;

    private const string ComplexPage = """
        <!DOCTYPE html><html  lang="ru"><head><title>Жилой комплекс O'z Makon в Ташкенте</title>
        <link rel="canonical" href="https://immo.uz/novostroyki/zhk-oz-makon__109">
        <script type="application/ld+json" id="schema-org-graph">{
          "@context": "https://schema.org",
          "@graph": [
            {"@id": "https://immo.uz/novostroyki/zhk-oz-makon__109/#product", "@type": "Product", "name": "detail",
             "offers": {"@type": "AggregateOffer", "priceCurrency": "UZS", "lowPrice": 60004, "highPrice": 111000,
                        "offerCount": 1, "priceValidUntil": "2027-12-30T00:00:00.000Z"}},
            {"@id": "https://immo.uz/#/schema/image/82d8b3", "@type": "ImageObject", "url": "https://immo.uz/_ipx/f_webp/images/icon-full.png"}]}</script>
        </head><body><div id="__nuxt"><a href="/novostroyki/zastroyshik-golden-house__4">Golden House</a></div>
        <script>window.__NUXT__=(function(a,b,c,d,e,f){e.location={slug:"tashkent",region_name:"г. Ташкент"};return {data:{
        "92NZFMEP3w":{data:{id:109,slug:"oz-makon",slug_id:"oz-makon__109",name:"O'z Makon",name_ru:"O'z Makon",name_uz:"O'z Makon",
          location:{slug:"tashkent",region_name_ru:"г. Ташкент",region_name_uz:"Toshkent sh.",district_name_ru:"Мирабадский район",
            district_name_uz:"Mirobod tumani",address_ru:"Ул. Синтетическая",address_uz:"Sintetik ko'ch.",latitude:"41.2915606",
            longitude:"69.2979215",map_image:"product_addresses\u002Fcomplex-map.webp",region_name:"г. Ташкент",
            district_name:"Мирабадский район",address:"Ул. Синтетическая",landmark:"Синтетический ориентир"},
          min_price:60004,max_price:111000,min_price_per_meter:1648,max_price_per_meter:2586,currency:a,currency_ru:a,currency_uz:a,
          class_name:"Бизнес",class_name_ru:"Бизнес",class_name_uz:"Biznes",rental_period:"01.07.2027",
          rental_period_label:"Строится до 3 кв. 2027 г.",rental_period_ru:"Строится до 3 кв. 2027 г.",rental_period_uz:"2027 y. 3 kv. gacha qurilmoqda",
          availability:"in_stock",organization:{id:4,slug:"golden-house",slug_id:"golden-house__4",name:"Golden House",
            logo:"organizations_logo\u002Flogo.png",finished_projects:18,in_progress_projects:11,phones:["+998000000001"]},
          metros:[{id:9,slug:"toshkent",name:"Тошкент",distance:1000,line:{value:1,label:"Узбекистанская линия"}}],energy_rating:"A"}},
        oZkHrufyxf:{data:{main:"products\u002Fmain.webp",grouped:[{src:"products\u002Ffacade.jpg",group:1},{src:"products\u002Fyard.jpg",group:6},
          {src:"..\u002F..\u002Fsecret.txt",group:6}],groups:{"1":{value:1,label_ru:"Фасад"},"6":{value:6,label_ru:"Двор"}}}},
        HQwUVs5dIK:{data:[],meta:{current_page:1,path:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fbuildings\u002Foz-makon\u002Fhousings",per_page:30,total:0}},
        ERexvs6abt:{data:[{id:168,name:"Ипотека",announcement:"Гибридная ипотека на 15 лет",description:"Synthetic bank terms",
          type:"mortgage",is_main:c,active_until:d}]},
        BGqXFj8Fff:{data:{description:"\u003Cp\u003ESynthetic complex.\u003C\u002Fp\u003E\u003Ch3\u003EИнфраструктура\u003C\u002Fh3\u003E\u003Cp\u003EШкола рядом.\u003Cbr\u003EПарк рядом.\u003C\u002Fp\u003E",
          description_uz:"\u003Cp\u003ESintetik majmua.\u003C\u002Fp\u003E",attributes:[
          {id:3,slug:"class",name:"Класс ЖК",type:"radio",value:"Бизнес",variants:[]},
          {id:8,slug:"wall",name:"Стены",type:"radio",value:"Газоблок",variants:[]},
          {id:11,slug:"underground-parking",name:"Подземная парковка",type:"number",value:"Есть",variants:[]},
          {id:12,slug:"security",name:"Охрана",type:"bool",value:"Нет",variants:[]},
          {id:13,slug:"ceiling-height",name:"Высота потолков",type:"radio",value:"от 3 м",variants:[]},
          {id:16,slug:"finishing",name:"Отделка",type:"radio",value:"Чистовая отделка",variants:[]},
          {id:17,slug:"area",name:"Площадь",type:"number",value:"0.2 га",variants:[]},
          {id:32,slug:"number-of-housings",name:"Количество корпусов",type:"number",value:9,variants:[]},
          {id:d,slug:"floors",name:d,type:"text",value:d,variants:[]}]}},
        o9B0nto6Yk:{data:[{name:"1 комнатные",name_uz:"1 xonali",price_range:"от 60 004 у.е. до 65 000 у.е.",rooms_count:1,
          rooms_count_label:"2 предложения",min_area:36.41,apartments:[]},
          {name:"2 комнатные",price_range:"от 83 126 у.е. до 111 000 у.е.",rooms_count:2,rooms_count_label:"1 предложение",min_area:50.44}],meta:{total:2}},
        "0H2Od746xt":{data:[f,{id:298467,slug:"50-m2-2-komn-kvartira-5-16-1",name:"50 м², 2-комн. квартира, 5\u002F16",price:83126,price_per_meter:1648,
          currency:a,is_price_from:c,has_mortgage:b,rooms_count:"2 комнаты",area:50.44,floor:5,total_floors:16,rental_period:"до 3 кв. 2027 г.",finishing_name:d}],
          links:{next:d},meta:{current_page:1,last_page:1,path:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fbuildings\u002Foz-makon\u002Fapartments",per_page:20,total:2}},
        "6hxPIGU8Wh":{data:[f],links:{next:d},meta:{current_page:1,last_page:1,path:"https:\u002F\u002Fmain.immo.uz\u002Fapi\u002Fv1\u002Fbuildings\u002Foz-makon\u002Fapartments",per_page:5,total:1}},
        afADQLZQd0:{data:[{id:108,slug:"oz-mahal",slug_id:"oz-mahal__108",name:"O'z Mahal",min_price:78828,currency:a,location:{slug:"tashkent"}}]}},
        state:{"$snuxt-i18n-meta":{}},once:new Set([]),_errors:{},serverRendered:b,path:"\u002Fnovostroyki\u002Fzhk-oz-makon__109",pinia:{}}}("y.e.",true,false,null,{},
        {id:298468,slug:"36-m2-1-komn-kvartira-2-16-16",name:"36 м², 1-комн. квартира, 2-16\u002F16",price:60004,price_per_meter:1648,currency:"y.e.",
         is_price_from:true,has_mortgage:true,rooms_count:"1 комната",area:36.4,floor:"2-16",total_floors:16,rental_period:"до 3 кв. 2027 г.",finishing_name:null}));</script>
        </body></html>
        """;
}
