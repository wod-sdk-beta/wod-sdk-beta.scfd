using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realt24;

namespace ScfdAdapters.Tests.Unit.Sources.Realt24;

// Synthetic fixtures shaped like realt24.uz pages probed 2026-11-27: Next.js __NEXT_DATA__ React Query results.
public sealed class Realt24CaptureReaderTests
{
    private const string Listing = "https://realt24.uz/listing/100/";
    private readonly Realt24CaptureReader _reader = new();

    [Fact]
    public async Task ReadAsync_ShouldDiscoverOwnAdsAndNextPage_WhenPageIsARentCatalog()
    {
        var result = await _reader.ReadAsync(Page(Realt24SourceAdapter.RentCatalog,
            Catalog("rent", page: 1, hasNext: true, """
                {"id":"201","categoryType":{"key":"rent"}},
                {"id":"202","categoryType":{"key":"rent"}},
                {"id":"201","categoryType":{"key":"rent"}},
                {"id":"203","categoryType":{"key":"dailyrent"}}
                """)));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://realt24.uz/listing/201/", ExternalKey = "201" },
            new DiscoveredUrl { Url = "https://realt24.uz/listing/202/", ExternalKey = "202" },
            new DiscoveredUrl { Url = Realt24SourceAdapter.RentCatalog + "?page=2", IsListing = true });
    }

    [Fact]
    public async Task ReadAsync_ShouldDiscoverNoNextPage_WhenCatalogPageIsTheLast()
    {
        string last = Realt24SourceAdapter.SaleCatalog + "?page=34";
        var result = await _reader.ReadAsync(Page(last,
            Catalog("sale", page: 34, hasNext: false, """{"id":"301","categoryType":{"key":"sale"}}""")));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(new DiscoveredUrl { Url = "https://realt24.uz/listing/301/", ExternalKey = "301" });
    }

    [Theory]
    [InlineData("https://realt24.uz/toshkent/ijaraga-olmoq/kvartiralar/?page=3", "rent", 2)]
    [InlineData("https://realt24.uz/toshkent/ijaraga-olmoq/kvartiralar/", "sale", 1)]
    public async Task ReadAsync_ShouldFail_WhenCatalogIsNotTheRequestedPageOrSection(
        string url,
        string transaction,
        int page)
    {
        var result = await _reader.ReadAsync(Page(url,
            Catalog(transaction, page, hasNext: true, """{"id":"201","categoryType":{"key":"rent"}}""")));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldReadEveryStructuredField_WhenPageIsAnAd()
    {
        var result = await _reader.ReadAsync(Page(Listing, Detail));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures
            .Should().ContainSingle().Subject;
        capture.ExternalKey.Should().Be("100");
        capture.Url.Should().Be(Listing);
        capture.OriginKey.Should().Be("realt24.uz:ad:100");
        capture.Locale.Should().Be("uz-Latn");
        capture.PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 11, 27, 14, 13, 19, 627, TimeSpan.Zero).AddTicks(1000));
        capture.Media.Select(media => media.Url).Should().Equal(
            "https://storage.realt24.uz/files/aa/photo-a.webp", "https://storage.realt24.uz/files/bb/photo-b.webp");

        var product = capture.Structured[0];
        product.GetProperty("@type").GetString().Should().Be("Product");
        product.GetProperty("offers").GetProperty("price").GetDecimal().Should().Be(600m);
        product.GetProperty("offers").GetProperty("priceCurrency").GetString().Should().Be("USD");
        product.GetProperty("location").GetProperty("geo").GetProperty("latitude").GetDecimal().Should().Be(41.304235m);

        var envelope = capture.Structured[1].GetProperty("sourceFields");
        envelope.GetProperty("schema").GetString().Should().Be("realt24.ad.v1");
        envelope.GetProperty("parserVersion").GetString().Should().Be("realt24-next@1");
        var fields = envelope.GetProperty("fields");
        fields.GetProperty("externalId").GetString().Should().Be("100");
        fields.GetProperty("localeType").GetString().Should().Be("uz");
        fields.GetProperty("title").GetString().Should().Be("Ijaraga 2 xonali kvartira − 54 m²");
        fields.GetProperty("secondaryTitle").GetString().Should().Be("2 xonali kvartira − 54 m², 3/9 qavat");
        fields.GetProperty("description").GetString().Should().Be("Synthetic description.\nTuman: Yashnobod");
        fields.GetProperty("status").GetString().Should().Be("active");
        fields.GetProperty("transactionType").GetString().Should().Be("rent");
        fields.GetProperty("categoryKey").GetString().Should().Be("rentresidential");
        fields.GetProperty("subCategoryKey").GetString().Should().Be("flatrent");
        fields.GetProperty("subCategoryName").GetString().Should().Be("Kvartira");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(600m);
        fields.GetProperty("currencyType").GetString().Should().Be("USD");
        fields.GetProperty("prices").GetProperty("uzs").GetDecimal().Should().Be(7200000m);
        fields.GetProperty("prices").GetProperty("eur").GetDecimal().Should().Be(550m);
        fields.GetProperty("prices").GetProperty("rub").GetDecimal().Should().Be(49000m);
        fields.GetProperty("pricesPerUnit").GetProperty("usd").GetDecimal().Should().Be(11m);
        fields.GetProperty("priceUnit").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("isCommissioned").GetBoolean().Should().BeFalse();
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(54m);
        fields.GetProperty("roomCount").GetInt32().Should().Be(2);
        fields.GetProperty("floor").GetInt32().Should().Be(3);
        fields.GetProperty("buildingFloors").GetInt32().Should().Be(9);
        fields.GetProperty("ceilingHeightMetres").GetDecimal().Should().Be(2.8m);
        fields.GetProperty("city").GetString().Should().Be("Toshkent");
        fields.GetProperty("district").GetString().Should().Be("Yashnobod tumani");
        fields.GetProperty("street").GetString().Should().Be("Sinov koʻchasi");
        fields.GetProperty("house").GetString().Should().Be("12A");
        fields.GetProperty("addressText").GetString().Should().Be("Toshkent, Yashnobod tumani, Sinov koʻchasi, 12A");
        fields.GetProperty("locationRouteKey").GetString().Should().Be("texnopark");
        fields.GetProperty("locationTypeKey").GetString().Should().Be("Metro");
        fields.GetProperty("latitude").GetDecimal().Should().Be(41.304235m);
        fields.GetProperty("longitude").GetDecimal().Should().Be(69.323682m);
        var metro = fields.GetProperty("metros").EnumerateArray().Should().ContainSingle().Subject;
        metro.GetProperty("key").GetString().Should().Be("texnopark");
        metro.GetProperty("lineKey").GetString().Should().Be("uzbekistanIndependence");
        metro.GetProperty("distanceMetres").GetInt32().Should().Be(1063);
        fields.GetProperty("sellerId").GetString().Should().Be("10");
        fields.GetProperty("sellerRole").GetString().Should().Be("broker");
        fields.GetProperty("sellerRoleName").GetString().Should().Be("Dallol");
        fields.GetProperty("sellerName").GetString().Should().Be("Sinov Sotuvchi");
        fields.GetProperty("hasPhone").GetBoolean().Should().BeTrue();
        fields.GetProperty("videoUrl").GetString().Should().Be("https://video.example/clip");
        fields.GetProperty("viewCount").GetInt32().Should().Be(43);
        fields.GetProperty("tariffKey").GetString().Should().Be("premium");
        fields.GetProperty("postedAtText").GetString().Should().Be("27.11.2026");
        fields.GetProperty("createdAtUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 11, 26, 20, 10, 57, TimeSpan.Zero));
        fields.GetProperty("updatedAtUtc").GetDateTimeOffset().Should().Be(capture.PublishedAtUtc!.Value);
        fields.GetProperty("imageUrls").GetArrayLength().Should().Be(2);
        fields.GetProperty("layoutImageUrls").EnumerateArray().Single().GetString()
            .Should().Be("https://storage.realt24.uz/files/cc/plan.webp");
        var attributes = fields.GetProperty("attributes");
        attributes.GetProperty("Umumiy maydon").GetString().Should().Be("54");
        attributes.GetProperty("Ta'mir").GetString().Should().Be("Yevro");
        attributes.GetProperty("Devor materiali").GetString().Should().Be("Monolit");
        attributes.GetProperty("property.energyClass").GetString().Should().Be("B");
        envelope.GetRawText().Should().NotContain("+998").And.NotContain("isFavorite");

        using var projection = JsonDocument.Parse(capture.ContentProjection);
        projection.RootElement.GetProperty("fields").GetProperty("viewCount").ValueKind.Should().Be(JsonValueKind.Null);
        projection.RootElement.GetProperty("fields").GetProperty("roomCount").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task ReadAsync_ShouldReadTimesAsTashkentTime_WhenOffsetIsMissing()
    {
        // The page says the ad was added on 27.11.2026: 01:10 in Tashkent that day is still the 26th in UTC.
        string local = Detail.Replace("2026-11-26T20:10:57+00:00", "2026-11-27T01:10:57", StringComparison.Ordinal)
            .Replace("2026-11-27T14:13:19.6271+00:00", "2026-11-27T19:13:19.6271", StringComparison.Ordinal);

        var result = await _reader.ReadAsync(Page(Listing, local));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("createdAtUtc").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 11, 26, 20, 10, 57, TimeSpan.Zero));
        capture.PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 11, 27, 14, 13, 19, 627, TimeSpan.Zero).AddTicks(1000));
    }

    [Fact]
    public void JsonSchema_ShouldNameEveryEnvelopeFieldAsRequired()
    {
        var schema = Realt24SourceFields.JsonSchema;
        var properties = schema.GetProperty("properties");
        properties.GetProperty("schema").GetProperty("const").GetString().Should().Be(Realt24SourceFields.Schema);
        var fields = properties.GetProperty("fields");
        var names = fields.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        fields.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().BeEquivalentTo(names);
        names.Should().Contain(["priceAmount", "prices", "latitude", "metros", "sellerRole", "imageUrls", "attributes"]);
        fields.GetProperty("properties").GetProperty("imageUrls").GetProperty("maxItems").GetInt32().Should().Be(30);
        fields.GetProperty("properties").GetProperty("title").GetProperty("maxLength").GetInt32().Should().Be(500);
    }

    [Theory]
    [InlineData("\"key\":\"rent\"", "\"key\":\"dailyrent\"")]
    [InlineData("\"key\":\"flatrent\"", "\"key\":\"houserent\"")]
    [InlineData("/toshkent/ijaraga-olmoq", "/toshkent-viloyati/ijaraga-olmoq")]
    [InlineData("\"query\":{\"id\":\"100\"}", "\"query\":{\"id\":\"101\"}")]
    public async Task ReadAsync_ShouldFail_WhenAdIsOutsideTheTashkentApartmentScope(string published, string replacement)
    {
        var result = await _reader.ReadAsync(Page(Listing, Detail.Replace(published, replacement, StringComparison.Ordinal)));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Theory]
    [InlineData("https://realt24.uz/toshkent/ijaraga-olmoq/kvartiralar/", true)]
    [InlineData("https://realt24.uz/toshkent/sotib-olmoq/kvartiralar/?page=2", true)]
    [InlineData("https://realt24.uz/listing/25682/", true)]
    [InlineData("https://realt24.uz/toshkent/ijaraga-olmoq/kvartiralar/?sortBy=price", false)]
    [InlineData("https://realt24.uz/search", false)]
    [InlineData("https://realt24.uz/toshkent/ijaraga-olmoq/uylar/", false)]
    [InlineData("https://example.org/listing/25682/", false)]
    public void IsAllowed_ShouldAllowOnlyTheTwoCatalogsAndAdPages(string url, bool allowed)
    {
        _reader.IsAllowed(new Uri(url)).Should().Be(allowed);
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
        string transaction,
        int page,
        bool hasNext,
        string items)
    {
        return CatalogPage
            .Replace("@PATH@", transaction == "rent" ? "ijaraga-olmoq" : "sotib-olmoq", StringComparison.Ordinal)
            .Replace("@TRANSACTION@", transaction, StringComparison.Ordinal)
            .Replace("@PAGE@", page.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("@PREVIOUS@", page > 1 ? "true" : "false", StringComparison.Ordinal)
            .Replace("@NEXT@", hasNext ? "true" : "false", StringComparison.Ordinal)
            .Replace("@ITEMS@", items, StringComparison.Ordinal);
    }

    private const string CatalogPage = """
        <html lang="uz"><body>
        <a href="https://realt24.uz/listing/999/">Newest ad elsewhere</a>
        <script id="__NEXT_DATA__" type="application/json">
        {"props":{"pageProps":{
          "seoPage":{"canonicalUrl":"/toshkent/@PATH@/kvartiralar",
            "searchRequest":{"categoryType":"@TRANSACTION@","categoryIds":["21"],"subCategoryIds":["24"]},
            "address":{"title":"Toshkent","routeKey":"tashkentcity","typeKey":"region","isCity":true}},
          "dehydratedState":{"mutations":[],"queries":[
            {"queryKey":["/properties","page=1&perPage=16&sortBy=dateDesc"],
             "state":{"data":{"data":[{"id":"999"}],"meta":{"currentPage":1,"hasNext":true}}}},
            {"queryKey":["/properties","addressRouteKey=tashkentcity&addressTypeKey=region&categoryType=@TRANSACTION@&page=@PAGE@&perPage=15&sortBy=recommended&subCategoryIds=4%2C6"],
             "state":{"data":{"data":[@ITEMS@],
               "meta":{"currentPage":@PAGE@,"totalPages":34,"pageSize":15,"totalCount":504,"hasPrevious":@PREVIOUS@,"hasNext":@NEXT@}}}}
          ]}}},
         "page":"/[...paths]","query":{"paths":["toshkent","@PATH@","kvartiralar"]},"locale":"uz"}
        </script></body></html>
        """;

    private const string Detail = """
        <html data-currency="usd" lang="uz"><body>
        <ol><li><a href="/toshkent/ijaraga-olmoq">Ijara</a></li></ol>
        <div><span>qo&#x27;shildi: <time dateTime="27.11.2026"><span class="flex-none">27.11.2026</span></time></span></div>
        <h2>Ijaraga 2 xonali kvartira − 54 m²</h2>
        <script id="__NEXT_DATA__" type="application/json">
        {"props":{"pageProps":{"dehydratedState":{"mutations":[],"queries":[
          {"queryKey":["/properties/100",""],"state":{"data":{
            "id":"100","type":"Property","name":"Ijaraga 2 xonali kvartira − 54 m²",
            "secondaryName":"2 xonali kvartira − 54 m², 3/9 qavat","statusKey":"active",
            "price":{"uzs":7200000,"usd":600,"rub":49000,"eur":550},
            "priceByUnit":{"uzs":132000,"usd":11,"rub":900,"eur":10},"unit":null,"currency":"usd",
            "description":"Synthetic description.\nTuman: Yashnobod","phone":"+998000000000",
            "videoLink":"https://video.example/clip","viewCount":43,"isCommissioned":false,
            "imageSets":[
              {"guid":"a","original":"https://storage.realt24.uz/files/aa/photo-a.webp","w300":"https://storage.realt24.uz/files/aa/photo-a.w300.webp"},
              {"guid":"b","original":"https://storage.realt24.uz/files/bb/photo-b.webp"},
              {"guid":"a","original":"https://storage.realt24.uz/files/aa/photo-a.webp"}],
            "layoutImageSets":[{"guid":"c","original":"https://storage.realt24.uz/files/cc/plan.webp"}],
            "isFavorite":false,"isHidden":false,
            "createdAt":"2026-11-26T20:10:57+00:00","updatedAt":"2026-11-27T14:13:19.6271+00:00",
            "publishedAt":"2026-11-27T14:13:19.6271+00:00","tariffKey":"premium",
            "categoryType":{"id":"2","type":"CategoryType","key":"rent","name":"Ijara"},
            "category":{"id":"21","type":"Category","key":"rentresidential","name":"Turar-joy"},
            "subCategory":{"id":"24","type":"SubCategory","key":"flatrent","name":"Kvartira"},
            "address":{"id":"1","type":"Address","area":"Sinov koʻchasi","house":"12A",
              "geoLocation":{"latitude":41.304235,"longitude":69.323682},
              "fullAddress":"Toshkent, Yashnobod tumani, Sinov koʻchasi, 12A",
              "addressRouteKey":"texnopark","addressTypeKey":"Metro",
              "metros":[{"id":"37","type":"PropertyMetro","key":"texnopark","routeKey":"uzbekistanIndependence","name":"Texnopark","distance":1063}]},
            "propertyUser":{"id":"10","type":"PropertyUser","firstName":"Sinov","lastName":"Sotuvchi","avatarUrl":null,
              "role":{"id":"2","type":"Role","key":"broker","name":"Dallol"}},
            "energyClass":"B"}}},
          {"queryKey":["/properties/100/attributes",""],"state":{"data":[
            {"type":"PropertyAttributeGroup","groupName":"Kvartira haqida","attributes":[
              {"id":"1","type":"PropertyAttribute","name":"Umumiy maydon","unit":"squaremeter","value":"54"},
              {"id":"8","type":"PropertyAttribute","name":"Xonalar","unit":"empty","value":"2"},
              {"id":"17","type":"PropertyAttribute","name":"Qavat","unit":"empty","value":"3"},
              {"id":"19","type":"PropertyAttribute","name":"Binoning qavatlari","unit":"empty","value":"9"},
              {"id":"20","type":"PropertyAttribute","name":"Shift balandligi","unit":"meter","value":"2.8"},
              {"id":"22","type":"PropertyAttribute","name":"Ta'mir","unit":"empty","value":"Yevro"}]},
            {"type":"PropertyAttributeGroup","groupName":"Bino haqida","attributes":[
              {"id":"42","type":"PropertyAttribute","name":"Devor materiali","unit":"empty","value":"Monolit"}]}]}},
          {"queryKey":["/properties","addressRouteKey=texnopark&addressTypeKey=Metro&categoryType=rent&page=1&perPage=16"],
           "state":{"data":{"data":[{"id":"777"}],"meta":{"currentPage":1}}}},
          {"queryKey":["/seo-pages/breadcrumbs","categoryType=rent"],"state":{"data":[
            {"type":"Breadcrumb","name":"Ijara","pageUrl":"/toshkent/ijaraga-olmoq"},
            {"type":"Breadcrumb","name":"kvartira","pageUrl":"/toshkent/ijaraga-olmoq/kvartiralar"}]}}
        ]}}},
         "page":"/listing/[id]","query":{"id":"100"},"locale":"uz"}
        </script></body></html>
        """;
}
