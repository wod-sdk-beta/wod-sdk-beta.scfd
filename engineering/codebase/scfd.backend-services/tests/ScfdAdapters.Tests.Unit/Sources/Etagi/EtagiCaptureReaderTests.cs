using System.Globalization;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Etagi;

namespace ScfdAdapters.Tests.Unit.Sources.Etagi;

// Synthetic fixtures shaped like tashkent.etagi.com pages probed 2026-11-27: data-testid blocks and a JSON state.
public sealed class EtagiCaptureReaderTests
{
    private const string SaleAd = "https://tashkent.etagi.com/realty/100/";
    private const string RentAd = "https://tashkent.etagi.com/realty_rent/200/";
    private const string AgentName = "Тестов Агент Тестович";
    private readonly EtagiCaptureReader _reader = new();

    [Fact]
    public async Task ReadAsync_ShouldDiscoverAdsAndNextPage_WhenPageIsASaleCatalog()
    {
        var result = await _reader.ReadAsync(Page(EtagiSourceAdapter.SaleCatalog,
            Catalog("sale", page: 1, count: 3530, """
                {"object_id":301,"action_sl":"sale","class":"flats"},
                {"object_id":302,"action_sl":"sale","class":"flats"},
                {"object_id":301,"action_sl":"sale","class":"flats"},
                {"object_id":303,"action_sl":"sale","class":"cottages"},
                {"object_id":304,"action_sl":"lease","class":"flats"}
                """)));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://tashkent.etagi.com/realty/301/", ExternalKey = "301" },
            new DiscoveredUrl { Url = "https://tashkent.etagi.com/realty/302/", ExternalKey = "302" },
            new DiscoveredUrl { Url = EtagiSourceAdapter.SaleCatalog + "?page=2", IsListing = true });
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverTheNextPage_WhenCatalogPageIsInTheMiddle()
    {
        var result = await _reader.ReadAsync(Page(EtagiSourceAdapter.SaleCatalog + "?page=2",
            Catalog("sale", page: 2, count: 3530, """{"object_id":311,"action_sl":"sale","class":"flats"}""")));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://tashkent.etagi.com/realty/311/", ExternalKey = "311" },
            new DiscoveredUrl { Url = EtagiSourceAdapter.SaleCatalog + "?page=3", IsListing = true });
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverNoNextPage_WhenCatalogPageIsTheLast()
    {
        // 74 rent ads at 30 a page: page 3 holds the last 14.
        var result = await _reader.ReadAsync(Page(EtagiSourceAdapter.RentCatalog + "?page=3",
            Catalog("lease", page: 3, count: 74, """{"object_id":401,"action_sl":"lease","class":"flats"}""")));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://tashkent.etagi.com/realty_rent/401/", ExternalKey = "401" });
    }

    [Theory]
    [InlineData("https://tashkent.etagi.com/realty/?page=3", "sale", 2, "{\"object_id\":301}")]
    [InlineData("https://tashkent.etagi.com/realty/", "lease", 1, "{\"object_id\":301}")]
    [InlineData("https://tashkent.etagi.com/realty/", "sale", 1, "")]
    public async Task ReadAsync_ShouldFail_WhenCatalogIsNotTheRequestedPageOrSection(
        string url,
        string deal,
        int page,
        string items)
    {
        var result = await _reader.ReadAsync(Page(url, Catalog(deal, page, count: 3530, items)));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldReadEveryStructuredField_WhenPageIsASaleAd()
    {
        var result = await _reader.ReadAsync(Page(SaleAd, SaleDetail));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures
            .Should().ContainSingle().Subject;
        capture.ExternalKey.Should().Be("100");
        capture.Url.Should().Be(SaleAd);
        capture.OriginKey.Should().Be("tashkent.etagi.com:object:100");
        capture.Locale.Should().Be("ru");
        capture.PublishedAtUtc.Should().BeNull();
        capture.Media.Select(media => media.Url).Should().Equal(
            "https://cdn.esoft.digital/content/cluster/test/aa.jpeg", "https://cdn.esoft.digital/content/cluster/test/bb.jpeg");

        var product = capture.Structured[0];
        product.GetProperty("@type").GetString().Should().Be("Product");
        product.GetProperty("offers").GetProperty("price").GetDecimal().Should().Be(269000m);
        product.GetProperty("offers").GetProperty("priceCurrency").GetString().Should().Be("USD");
        product.GetProperty("offers").GetProperty("businessFunction").GetString().Should().EndWith("#Sell");
        product.GetProperty("location").GetProperty("address").GetProperty("streetAddress").GetString().Should().Be("Тестовая, 4а");
        product.GetProperty("location").GetProperty("geo").GetProperty("latitude").GetDecimal().Should().Be(41.281789m);

        var envelope = capture.Structured[1].GetProperty("sourceFields");
        envelope.GetProperty("schema").GetString().Should().Be("etagi.ad.v1");
        envelope.GetProperty("parserVersion").GetString().Should().Be("etagi-html@1");
        var fields = envelope.GetProperty("fields");
        fields.GetProperty("externalId").GetString().Should().Be("100");
        fields.GetProperty("url").GetString().Should().Be(SaleAd);
        fields.GetProperty("localeType").GetString().Should().Be("ru");
        fields.GetProperty("title").GetString().Should().Be("4-комн. квартира, 125м², 11/12 этаж");
        fields.GetProperty("pageTitle").GetString().Should().Be("4к, 125м², 11/12 этаж, ул. Тестовая, 4а, Ташкент, квартира");
        fields.GetProperty("description").GetString().Should().Be("Synthetic description.\nЗвоните: [phone]");
        fields.GetProperty("status").GetString().Should().Be("active");
        fields.GetProperty("transactionType").GetString().Should().Be("sale");
        fields.GetProperty("realtyClass").GetString().Should().Be("flats");
        fields.GetProperty("objectType").GetString().Should().Be("flat");
        fields.GetProperty("objectTypeText").GetString().Should().Be("квартиры");
        fields.GetProperty("objectTypeId").GetInt32().Should().Be(1);
        fields.GetProperty("ticketTypeId").GetInt32().Should().Be(1);
        fields.GetProperty("propertyId").GetString().Should().Be("900");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(269000m);
        fields.GetProperty("priceCurrencyType").GetString().Should().Be("UE");
        fields.GetProperty("pricePerSquareMetre").GetDecimal().Should().Be(2152m);
        fields.GetProperty("priceText").GetString().Should().Be("269 000 у.е.");
        fields.GetProperty("pricePeriodText").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("deposit").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(125m);
        fields.GetProperty("totalAreaSquareMetres").GetDecimal().Should().Be(125.5m);
        fields.GetProperty("kitchenAreaSquareMetres").GetDecimal().Should().Be(20m);
        fields.GetProperty("ceilingHeightMetres").GetDecimal().Should().Be(3m);
        fields.GetProperty("roomCount").GetInt32().Should().Be(4);
        fields.GetProperty("floor").GetInt32().Should().Be(11);
        fields.GetProperty("buildingFloors").GetInt32().Should().Be(12);
        fields.GetProperty("buildingYear").GetInt32().Should().Be(2023);
        fields.GetProperty("deadlineYear").GetInt32().Should().Be(2024);
        fields.GetProperty("onDeadline").GetBoolean().Should().BeTrue();
        fields.GetProperty("repairTypeId").GetString().Should().Be("7");
        fields.GetProperty("repairText").GetString().Should().Be("Евроремонт");
        fields.GetProperty("wallId").GetString().Should().Be("75");
        fields.GetProperty("wallsText").GetString().Should().Be("Кирпичные");
        fields.GetProperty("isStudio").GetBoolean().Should().BeFalse();
        fields.GetProperty("studioTypeId").GetInt32().Should().Be(1);
        fields.GetProperty("isNewBuilding").GetBoolean().Should().BeFalse();
        fields.GetProperty("euro").GetBoolean().Should().BeFalse();
        fields.GetProperty("isExclusive").GetBoolean().Should().BeTrue();
        fields.GetProperty("isSellOff").GetBoolean().Should().BeFalse();
        fields.GetProperty("debtTransfer").GetBoolean().Should().BeFalse();
        fields.GetProperty("shareSale").GetBoolean().Should().BeFalse();
        fields.GetProperty("hasInstallment").GetBoolean().Should().BeTrue();
        fields.GetProperty("withStuff").GetBoolean().Should().BeFalse();
        fields.GetProperty("onlineShowing").GetBoolean().Should().BeTrue();
        fields.GetProperty("rentalPeriodId").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("utilitiesCost").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("city").GetString().Should().Be("Ташкент");
        fields.GetProperty("cityDistrict").GetString().Should().Be("Яккасарайский район");
        fields.GetProperty("district").GetString().Should().Be("Яккасарайский");
        fields.GetProperty("street").GetString().Should().Be("Тестовая");
        fields.GetProperty("house").GetString().Should().Be("4а");
        fields.GetProperty("newComplex").GetString().Should().Be("ЖК Тест");
        fields.GetProperty("addressText").GetString().Should().Be("Ташкент, ул. Тестовая, д. 4а");
        fields.GetProperty("latitude").GetDecimal().Should().Be(41.281789m);
        fields.GetProperty("longitude").GetDecimal().Should().Be(69.25644m);
        fields.GetProperty("cityId").GetString().Should().Be("1706");
        fields.GetProperty("cityDistrictId").GetString().Should().Be("3153");
        fields.GetProperty("districtId").GetString().Should().Be("3954");
        fields.GetProperty("streetId").GetString().Should().Be("5001");
        fields.GetProperty("addressId").GetString().Should().Be("6001");
        fields.GetProperty("newHousesId").GetString().Should().Be("7001");
        var metros = fields.GetProperty("metros").EnumerateArray().ToArray();
        metros.Should().HaveCount(2);
        metros[0].GetProperty("id").GetString().Should().Be("447");
        metros[0].GetProperty("name").GetString().Should().Be("Айбек");
        metros[0].GetProperty("distanceMetres").GetInt32().Should().Be(1700);
        metros[1].GetProperty("name").GetString().Should().Be("метро Тестовая");
        metros[1].GetProperty("distanceMetres").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("timeToMetroMinutes").GetInt32().Should().Be(26);
        fields.GetProperty("metroDistanceMetres").GetInt32().Should().Be(1700);
        fields.GetProperty("agentId").GetString().Should().Be("10");
        fields.GetProperty("officeId").GetString().Should().Be("575");
        fields.GetProperty("hasPhone").GetBoolean().Should().BeTrue();
        fields.GetProperty("photoCount").GetInt32().Should().Be(3);
        fields.GetProperty("hasVideos").GetBoolean().Should().BeFalse();
        fields.GetProperty("updatedAtText").GetString().Should().Be("27.11.26");
        fields.GetProperty("updatedAtUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 11, 27, 7, 18, 18, 955, TimeSpan.Zero));
        fields.GetProperty("breadcrumbs").EnumerateArray().Select(crumb => crumb.GetString())
            .Should().Equal("Главная", "Квартиры", "Яккасарайский", "Код объекта 100");
        fields.GetProperty("imageUrls").GetArrayLength().Should().Be(2);
        var attributes = fields.GetProperty("attributes");
        attributes.GetProperty("Общая площадь").GetString().Should().Be("125 м²");
        attributes.GetProperty("Этаж/Этажность").GetString().Should().Be("11/12");
        attributes.GetProperty("Стены").GetString().Should().Be("Кирпичные");
        attributes.GetProperty("meta.concierge").GetString().Should().Be("true");
        attributes.GetProperty("meta.elevator").GetString().Should().Be("3,2");
        attributes.GetProperty("property.entrance_id").GetString().Should().Be("8001");
        attributes.GetProperty("property.districttr").GetString().Should().Be("yakkasarajjskijj");
        attributes.TryGetProperty("meta.balcon", out _).Should().BeFalse();
        attributes.TryGetProperty("meta.ceiling_height", out _).Should().BeFalse();
        attributes.TryGetProperty("property._ticket_id", out _).Should().BeFalse();
        Strings(envelope).Should().NotContain(text => text.Contains("+998") || text.Contains(AgentName)
            || text.Contains("agent.jpg") || text.Contains("000 00 00"));

        using var projection = JsonDocument.Parse(capture.ContentProjection);
        projection.RootElement.GetProperty("fields").GetProperty("roomCount").GetInt32().Should().Be(4);
    }

    [Fact]
    public async Task ReadAsync_ShouldReadUpdateTimeAsTashkentTime_WhenOffsetIsMissing()
    {
        // The page says the ad changed on 27.11.26; 12:18 in Tashkent is 07:18 UTC.
        var result = await _reader.ReadAsync(Page(SaleAd, SaleDetail.Replace("07:18:18.955Z", "12:18:18.955", StringComparison.Ordinal)));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        capture.Structured[1].GetProperty("sourceFields").GetProperty("fields").GetProperty("updatedAtUtc").GetDateTimeOffset()
            .Should().Be(new DateTimeOffset(2026, 11, 27, 7, 18, 18, 955, TimeSpan.Zero));
    }

    [Fact]
    public async Task ReadAsync_ShouldReadRentTerms_WhenPageIsARentAd()
    {
        var result = await _reader.ReadAsync(Page(RentAd, RentDetail));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures
            .Should().ContainSingle().Subject;
        capture.OriginKey.Should().Be("tashkent.etagi.com:object:200");
        capture.Media.Select(media => media.Url).Should().Equal("https://cdn.esoft.digital/content/cluster/test/main.jpeg");
        capture.Structured[0].GetProperty("offers").GetProperty("businessFunction").GetString().Should().EndWith("#LeaseOut");

        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("url").GetString().Should().Be(RentAd);
        fields.GetProperty("transactionType").GetString().Should().Be("lease");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(850m);
        fields.GetProperty("priceText").GetString().Should().Be("850 у.е.");
        fields.GetProperty("pricePeriodText").GetString().Should().Be("мес.");
        fields.GetProperty("deposit").GetDecimal().Should().Be(1700m);
        fields.GetProperty("rentalPeriodId").GetInt32().Should().Be(2);
        fields.GetProperty("shortPeriod").GetBoolean().Should().BeFalse();
        fields.GetProperty("bedsCount").GetInt32().Should().Be(4);
        fields.GetProperty("animalsAllowed").GetBoolean().Should().BeFalse();
        fields.GetProperty("childrenAllowed").GetBoolean().Should().BeTrue();
        fields.GetProperty("forStudents").GetBoolean().Should().BeFalse();
        fields.GetProperty("withoutFurniture").GetBoolean().Should().BeFalse();
        fields.GetProperty("utilitiesCost").GetBoolean().Should().BeTrue();
        fields.GetProperty("utilitiesMeters").GetBoolean().Should().BeTrue();
        fields.GetProperty("utilitiesHeating").GetBoolean().Should().BeFalse();
        fields.GetProperty("isExclusive").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("street").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("addressText").GetString().Should().Be("Ташкент, Мирзо-Улугбекский район, массив Ц-1, д. 38");
        fields.GetProperty("repairText").GetString().Should().Be("Косметический ремонт");
        fields.GetProperty("hasPhone").GetBoolean().Should().BeFalse();
        fields.GetProperty("updatedAtText").GetString().Should().Be("26.11.26");
        var attributes = fields.GetProperty("attributes");
        attributes.GetProperty("Залог").GetString().Should().Be("1 700 у.е.");
        attributes.GetProperty("Коммунальные услуги").GetString().Should().Be("коммунальные платежи не включены в стоимость");
        attributes.GetProperty("Период аренды").GetString().Should().Be("длительный срок");
        attributes.GetProperty("meta.appliances").GetString().Should().Be("4,3");
        attributes.GetProperty("property.period").GetString().Should().Be("2");
        attributes.TryGetProperty("meta.komunal_cost", out _).Should().BeFalse();
    }

    [Fact]
    public void JsonSchema_ShouldNameEveryEnvelopeFieldAsRequired()
    {
        var schema = EtagiSourceFields.JsonSchema;
        var properties = schema.GetProperty("properties");
        properties.GetProperty("schema").GetProperty("const").GetString().Should().Be(EtagiSourceFields.Schema);
        var fields = properties.GetProperty("fields");
        var names = fields.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        fields.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().BeEquivalentTo(names);
        names.Should().Contain(["priceAmount", "kitchenAreaSquareMetres", "latitude", "metros", "deposit", "hasPhone", "imageUrls", "attributes"]);
        names.Should().NotContain(["agentName", "phone", "sellerName"]);
        fields.GetProperty("properties").GetProperty("imageUrls").GetProperty("maxItems").GetInt32().Should().Be(30);
        fields.GetProperty("properties").GetProperty("title").GetProperty("maxLength").GetInt32().Should().Be(500);
        fields.GetProperty("properties").GetProperty("attributes").GetProperty("maxProperties").GetInt32().Should().Be(40);
    }

    [Theory]
    [InlineData("\"action_sl\":\"sale\"", "\"action_sl\":\"lease\"")]
    [InlineData("\"class\":\"flats\"", "\"class\":\"cottages\"")]
    [InlineData("\"city\":\"Ташкент\"", "\"city\":\"Самарканд\"")]
    [InlineData("\"objectId\":\"100\"", "\"objectId\":\"101\"")]
    [InlineData("\"object_id\":100", "\"object_id\":101")]
    [InlineData("var data=", "var other=")]
    public async Task ReadAsync_ShouldFail_WhenAdIsOutsideTheTashkentApartmentScope(string published, string replacement)
    {
        SaleDetail.Should().Contain(published);
        var result = await _reader.ReadAsync(Page(SaleAd, SaleDetail.Replace(published, replacement, StringComparison.Ordinal)));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldFail_WhenAdIsReadUnderTheOtherCatalogPath()
    {
        var result = await _reader.ReadAsync(Page("https://tashkent.etagi.com/realty_rent/100/", SaleDetail));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Theory]
    [InlineData("https://tashkent.etagi.com/realty/", true)]
    [InlineData("https://tashkent.etagi.com/realty/?page=2", true)]
    [InlineData("https://tashkent.etagi.com/realty_rent/?page=3", true)]
    [InlineData("https://tashkent.etagi.com/realty/14889707/", true)]
    [InlineData("https://tashkent.etagi.com/realty_rent/14883549/", true)]
    [InlineData("https://tashkent.etagi.com/realty/?page=2&rooms[]=1", false)]
    [InlineData("https://tashkent.etagi.com/realty/?page=0", false)]
    [InlineData("https://tashkent.etagi.com/realty/page-2/page-3/", false)]
    [InlineData("https://tashkent.etagi.com/realty/14889707/photos/", false)]
    [InlineData("https://tashkent.etagi.com/realty/014889707/", false)]
    [InlineData("https://tashkent.etagi.com/zastr/", false)]
    [InlineData("https://tashkent.etagi.com/en-us/realty/", false)]
    [InlineData("https://tashkent.etagi.com/rest/realty/", false)]
    [InlineData("http://tashkent.etagi.com/realty/", false)]
    [InlineData("https://www.etagi.com/realty/14889707/", false)]
    public void IsAllowed_ShouldAllowOnlyTheTwoCatalogsAndAdPages(string url, bool allowed)
    {
        _reader.IsAllowed(new Uri(url)).Should().Be(allowed);
    }

    private static IEnumerable<string> Strings(JsonElement node)
    {
        return node.ValueKind switch
        {
            JsonValueKind.Object => node.EnumerateObject().SelectMany(property => Strings(property.Value).Prepend(property.Name)),
            JsonValueKind.Array => node.EnumerateArray().SelectMany(Strings),
            JsonValueKind.String => [node.GetString()!],
            _ => [],
        };
    }

    private static FetchedDocument Page(string url, string html)
    {
        var address = new Uri(url);
        return new()
        {
            RequestUrl = address, FinalUrl = address, Body = Encoding.UTF8.GetBytes(html),
            StatusCode = 200, ContentType = "text/html; charset=utf-8", FetchedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }

    private static string Catalog(
        string deal,
        int page,
        int count,
        string items)
    {
        bool sale = deal == "sale";
        string path = sale ? "/realty/" : "/realty_rent/";
        return CatalogPage
            .Replace("@PATH@", path, StringComparison.Ordinal)
            .Replace("@ORIGINAL@", page > 1 ? path + "?page=" + page.ToString(CultureInfo.InvariantCulture) : path, StringComparison.Ordinal)
            .Replace("@LIST@", sale ? "flats" : "rents", StringComparison.Ordinal)
            .Replace("@DEAL@", deal, StringComparison.Ordinal)
            .Replace("@COUNT@", count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("@OFFSET@", page > 1 ? ",\"offset\":" + ((page - 1) * 30).ToString(CultureInfo.InvariantCulture) : "", StringComparison.Ordinal)
            .Replace("@ITEMS@", items, StringComparison.Ordinal);
    }

    private const string CatalogPage = """
        <!DOCTYPE html><html class="no-js" lang="ru"><head><meta charSet="utf-8"/><title>Квартиры</title>
        <script>window._emetricsConfig={"withVisits":true,"botCheckCookieName":"altstats"}</script></head><body>
        <h1 class="d47ij title">Квартиры в Ташкенте</h1>
        <div data-testid="flats_listing_objects_count">@COUNT@ предложений</div>
        <div data-testid="object_card"><a href="/realty/999/">Card rendered on the server</a></div>
        <script>var data={"apis":{},
          "filters":{"@LIST@":{"protName":"spaceFlatsWithCharacteristics",
            "filter":["and",[["=","\"st\".\"mvDealType\"","@DEAL@"],["in","\"st\".\"mvObjectMainType\"",[1]]]],
            "limit":30,"maxLimit":30,"needCount":true,"count":@COUNT@@OFFSET@}},
          "lists":{"@LIST@":[@ITEMS@],"currencies":[{"value":"UE","course":1}]},
          "objects":{"aggregatesFlats":{"avgPrice":121216}},
          "settings":{"lang":"ru","defaultLocale":"ru-ru","url":"@PATH@","originalUrl":"@ORIGINAL@",
            "captchaWidgetAssetsURL":"/captcha-proxy"},
          "ui":{"activeCurrency":{"selected":"UE"}},"userData":{},"validation":{}}</script>
        </body></html>
        """;

    private const string SaleDetail = """
        <!DOCTYPE html><html class="no-js" lang="ru"><head><meta charSet="utf-8"/>
        <title>4к, 125м², 11/12 этаж, ул. Тестовая, 4а, Ташкент, квартира</title>
        <script>window._emetricsConfig={"withVisits":true,"botCheckCookieName":"altstats"}</script></head><body>
        <div data-testid="object_main_info"><div><span data-testid="object_title" class="t3fSU">4-комн. квартира<!-- -->, 125м²<!-- -->, 11/12 этаж</span></div>
        <div data-testid="object_address" class="Vs6MQ mfrBs">Ташкент<!-- -->, <!-- -->ул. Тестовая, д. 4а<div class="g7znr mfrBs"><span class=""><button type="button"><span class="plr_exj">На карте</span></button></span></div></div>
        <div class="FXMsO"><div class="fNLRl"><span data-testid="object_current_price" class="eypL8">269 000<!-- --> <!-- -->у.е.</span></div>
        <div class="S0UdP"><span class="eypL8">2 152<!-- --> <!-- -->у.е.</span><span>/<!-- -->м²</span></div></div></div>
        <div data-testid="object_description"><div><div>Описание</div></div><div class="o8Cyp"><span>Объявление изменено<!-- -->: <!-- -->27.11.26</span><div class="DPZBE"></div><span class="c2ENF"></span></div>
        <div><div class="tv2WS"><div><span>Synthetic description.
        Звоните: +998 90 000 00 00</span></div></div></div></div>
        <div data-testid="object_characteristics" class="qiK_n"><div>Характеристики</div><div class="vYrOb"><ul class="PpfZ1">
        <li class="gWNDI"><div class="SzYXB"><svg viewBox="0 0 24 24"><path d="M0 0h24v24H0z"></path></svg></div><div class="KTBTx"><span class="Y65Dj">Код объекта</span><span class="cfF2L"><span class="XVztD">100</span></span></div></li>
        <li class="gWNDI"><div class="SzYXB"><svg viewBox="0 0 24 24"><path d="M0 0"></path></svg></div><div class="KTBTx"><span class="Y65Dj">Общая площадь</span><span class="cfF2L"><span class="XVztD">125 м²</span></span></div></li>
        <li class="gWNDI"><div class="KTBTx"><span class="Y65Dj">Площадь кухни</span><span class="cfF2L"><span class="XVztD">20 м²</span></span></div></li>
        <li class="gWNDI"><div class="KTBTx"><span class="Y65Dj">Ремонт</span><span class="cfF2L"><span class="XVztD">Евроремонт</span></span></div></li>
        <li class="gWNDI"><div class="KTBTx"><span class="Y65Dj">Год постройки</span><span class="cfF2L"><span class="XVztD">2023</span></span></div></li>
        <li class="gWNDI"><div class="KTBTx"><span class="Y65Dj">Этаж/Этажность</span><span class="cfF2L"><span class="XVztD">11/12 </span></span></div></li>
        <li class="gWNDI"><div class="KTBTx"><span class="Y65Dj">Стены</span><span class="cfF2L"><span class="XVztD">Кирпичные</span></span></div></li>
        </ul></div></div>
        <div class="realtor"><span>5.0</span><span>Тестов Агент Тестович</span><button data-testid="realtor_call_button"><span>Показать телефон</span></button></div>
        <script>var data={"apis":{},"filters":{},
          "lists":{"currencies":[{"value":"UE","course":1},{"value":"UZS","course":11987.89}]},
          "objects":{
            "pageData":{"objectId":"100","realtyType":"flat","realtorId":10,"objectOfficeId":575},
            "realtor":{"id":10,"fio":"Тестов Агент Тестович","phone":"+998000000000","photo_url":"https://cdn.example/agent.jpg","avgRating":5},
            "groupedObjectMedia":{"byType":{"photos":[
              {"id":1,"fname":"https://cdn.esoft.digital/content/cluster/test/aa.jpeg","size":{"width":1672,"height":941}},
              {"id":2,"fname":"https://cdn.esoft.digital/content/cluster/test/bb.jpeg","size":{"width":864,"height":1184}},
              {"id":3,"fname":"https://cdn.esoft.digital/content/cluster/test/aa.jpeg","size":{"width":1672,"height":941}}]}},
            "flat":{"_object_id":900,"_ticket_id":100,"object_id":100,"action_sl":"sale","class":"flats","type":"flat",
              "type_text":"квартиры","object_type_id":1,"ticket_type_id":1,"status":"active",
              "notes":"Synthetic description.\nЗвоните: +998 90 000 00 00",
              "plate_notes":[{"type":"p","children":[{"bold":true,"text":"Synthetic description."}]}],
              "price":"269000","price_m2":"2152","square":125,"square_total":125.5,"square_kitchen":20,"rooms":4,"floor":11,
              "floors":12,"building_year":2023,"deadline_y":2024,"ondeadline":true,"keep":"7","wall_id":75,"studio":false,
              "studio_type":1,"isNewBuilding":false,"euro":false,"is_exclusive":true,"is_sell_off":false,"debt_transfer":false,
              "share_sale":false,"hasInstallment":true,"with_stuff":false,"online_showing":true,
              "city_id":1706,"city_district_id":3153,"district_id":3954,"street_id":5001,"address_id":6001,"address":6001,
              "newhouses_id":7001,"entrance_id":8001,"house_num":"4а","house_address_number":"4а","la":"41.281789","lo":"69.25644",
              "metro_stations":[{"id":447,"distance":1700,"name":"метро Айбек","stationName":"Айбек"},
                {"id":448,"distance":null,"name":"метро Тестовая","stationName":null}],
              "metro_station_id":447,"metro_name":"метро Айбек","metro_station":"Айбек","districttr":"yakkasarajjskijj",
              "time_to_metro":"26","metro_distance":"1700","user_id":10,"office_id":575,"media":{"photos":3},"has_videos":false,
              "main_photo":"https://cdn.esoft.digital/content/cluster/test/aa.jpeg","ad_updated_at":"2026-11-27T07:18:18.955Z",
              "meta":{"city":"Ташкент","city_district":"Яккасарайский район","district":"Яккасарайский","street":"Тестовая",
                "newcomplex":"ЖК Тест","walls":"Кирпичные"},
              "additional_meta":{"ceiling_height":3,"concierge":true,"elevator":[3,2],"balcon":null}}},
          "settings":{"lang":"ru","defaultLocale":"ru-ru","url":"/realty/100/","originalUrl":"/realty/100/"},
          "ui":{"activeCurrency":{"selected":"UE"}},"userData":{},"validation":{}}</script>
        <script>var afterSsrData={"serverBreadCrumbs":{"/realty/100/":[{"title":"Главная","url":"/"},{"title":"Квартиры","url":"/realty/"},
          {"title":"Яккасарайский","url":"/realty/?district_id[]=3954"},{"title":"Код объекта 100","url":"/"}]}}</script>
        </body></html>
        """;

    private const string RentDetail = """
        <!DOCTYPE html><html class="no-js" lang="ru"><head><meta charSet="utf-8"/><title>4к, 100м², 2/9 этаж, Ташкент, квартира</title></head><body>
        <span data-testid="object_title" class="t3fSU">4-комн. квартира<!-- -->, 100м²<!-- -->, 2/9 этаж</span>
        <div data-testid="object_address">Ташкент<!-- -->, <!-- -->Мирзо-Улугбекский район, массив Ц-1, д. 38<div><span><button type="button"><span>На карте</span></button></span></div></div>
        <div class="FXMsO"><div class="fNLRl"><span data-testid="object_current_price" class="eypL8">850<!-- --> <!-- -->у.е.</span><span class="nLGii">/<!-- -->мес.</span></div></div>
        <div data-testid="rental_conditions" id="rentalConditions"><div><div class="K146g"><div class="Mon0M">Условия аренды</div></div><dl class="eH0gD">
        <div class="kkMrm"><dt class="MPVEz">Залог</dt><dd class="gq__2"><span class="eypL8">1 700<!-- --> <!-- -->у.е.</span></dd></div>
        <div class="kkMrm"><dt class="MPVEz">Коммунальные услуги</dt><dd class="gq__2">коммунальные платежи не включены в стоимость</dd></div>
        <div class="kkMrm"><dt class="MPVEz">Период аренды</dt><dd class="gq__2">длительный срок</dd></div></dl></div></div>
        <div data-testid="object_description"><div class="o8Cyp"><span>Объявление изменено<!-- -->: <!-- -->26.11.26</span></div><div><span>АРЕНДА | 4-комнатная квартира</span></div></div>
        <div data-testid="object_characteristics"><ul>
        <li><div class="KTBTx"><span>Код объекта</span><span><span>200</span></span></div></li>
        <li><div class="KTBTx"><span>Ремонт</span><span><span>Косметический ремонт</span></span></div></li></ul></div>
        <script>var data={"objects":{
            "pageData":{"objectId":"200","realtyType":"rent"},
            "realtor":{"id":11,"fio":"Тестова Агент","phone":null},
            "groupedObjectMedia":{"byType":{"photos":[]}},
            "flat":{"object_id":200,"action_sl":"lease","class":"flats","type":"flat","status":"active","notes":"АРЕНДА | 4-комнатная квартира",
              "price":"850","price_m2":"9","deposit":1700,"square":100,"square_kitchen":15,"rooms":4,"floor":2,"floors":9,
              "rental_period":2,"period":2,"short_period":false,"beds_count":4,"animals_allowed":false,"children_allowed":true,
              "for_students":false,"without_furniture":false,"komunal_cost":true,"komunal_counts":true,"komunal_heating":false,
              "city_id":1706,"house_num":"38","la":"41.310948","lo":"69.289915",
              "meta":{"city":"Ташкент","city_district":"Мирзо-Улугбекский район, массив Ц-1","district":"Мирзо-Улугбекский","street":null},
              "main_photo":"https://cdn.esoft.digital/content/cluster/test/main.jpeg","media":{"photos":1},
              "ad_updated_at":"2026-11-26T01:03:32.091Z",
              "additional_meta":{"komunal_cost":"yes","appliances":[4,3],"tv":true}}},
          "settings":{"lang":"ru","url":"/realty_rent/200/"},"ui":{"activeCurrency":{"selected":"UE"}}};</script>
        </body></html>
        """;
}
