using System.Globalization;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;

namespace ScfdAdapters.Tests.Unit.Sources.Uybor;

// Synthetic fixtures shaped like api.uybor.uz catalog pages probed 2026-11-27: {"total":N,"results":[...]}.
public sealed class UyborCaptureReaderTests
{
    private const string RentPage2 =
        "https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=2";
    private readonly UyborCaptureReader _reader = new();

    [Fact]
    public async Task Read_ShouldCaptureEachItemOnceAndFollowTheNextPage_WhenMorePagesExist()
    {
        var read = await Read(UyborSourceAdapter.RentCatalog, Page(45, Item(301), Item(302), Item(301)));

        read.Captures.Select(capture => capture.ExternalKey).Should().Equal("301", "302");
        read.Captures.Select(capture => capture.Url).Should().Equal(
            "https://uybor.uz/listings/301", "https://uybor.uz/listings/302");
        read.Discovered.Should().Equal(new DiscoveredUrl { Url = RentPage2, IsListing = true });
        read.IsComplete.Should().BeFalse();
    }

    [Fact]
    public async Task Read_ShouldDiscoverNothing_WhenPageIsTheLast()
    {
        string last = RentPage2.Replace("page=2", "page=3", StringComparison.Ordinal);

        var read = await Read(last, Page(45, Item(341)));

        read.Captures.Should().ContainSingle().Which.ExternalKey.Should().Be("341");
        read.Discovered.Should().BeEmpty();
    }

    [Fact]
    public async Task Read_ShouldReturnNothing_WhenPageIsEmpty()
    {
        var read = await Read(RentPage2, Page(45));

        read.Captures.Should().BeEmpty();
        read.Discovered.Should().BeEmpty();
    }

    [Fact]
    public async Task Read_ShouldReadEveryStructuredField_WhenListingIsFull()
    {
        var read = await Read(UyborSourceAdapter.RentCatalog, Page(10102, Full));

        var capture = read.Captures.Should().ContainSingle().Subject;
        capture.ExternalKey.Should().Be("1001");
        capture.Url.Should().Be("https://uybor.uz/listings/1001");
        capture.OriginKey.Should().Be("uybor.uz:ad:1001");
        capture.RequestUrl.Should().Be(UyborSourceAdapter.RentCatalog);
        capture.PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 11, 27, 15, 15, 13, 229, TimeSpan.Zero));
        capture.Media.Select(media => (media.Url, media.Position)).Should().Equal(
            ("https://api.uybor.uz/api/v1/media/n/1001-a.jpg", 0), ("https://api.uybor.uz/api/v1/media/n/1001-b.jpg", 1));

        var product = capture.Structured[0];
        product.GetProperty("@type").GetString().Should().Be("Product");
        product.GetProperty("name").GetString().Should().Be("Synthetic two-room flat for rent.");
        product.GetProperty("offers").GetProperty("price").GetDecimal().Should().Be(500m);
        product.GetProperty("offers").GetProperty("priceCurrency").GetString().Should().Be("USD");
        product.GetProperty("offers").GetProperty("businessFunction").GetString().Should().EndWith("#LeaseOut");
        product.GetProperty("location").GetProperty("address").GetProperty("streetAddress").GetString().Should().Be("Sinov ko'chasi");
        product.GetProperty("location").GetProperty("geo").GetProperty("latitude").GetDecimal().Should().Be(41.326725m);

        var envelope = capture.Structured[1].GetProperty("sourceFields");
        envelope.GetProperty("schema").GetString().Should().Be("uybor.ad.v1");
        envelope.GetProperty("parserVersion").GetString().Should().Be("uybor-api@1");
        var fields = envelope.GetProperty("fields");
        fields.GetProperty("externalId").GetString().Should().Be("1001");
        fields.GetProperty("url").GetString().Should().Be(capture.Url);
        fields.GetProperty("operationType").GetString().Should().Be("rent");
        fields.GetProperty("categoryId").GetInt64().Should().Be(7);
        fields.GetProperty("subCategoryId").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("description").GetString().Should().Be("Synthetic two-room flat for rent.\nNear a school.");
        fields.GetProperty("price").GetDecimal().Should().Be(500m);
        fields.GetProperty("priceCurrency").GetString().Should().Be("usd");
        fields.GetProperty("priceType").GetString().Should().Be("all");
        fields.GetProperty("isPriceAuction").GetBoolean().Should().BeFalse();
        fields.GetProperty("pricePeriodUnit").GetString().Should().Be("month");
        fields.GetProperty("priceEquivalent").GetDecimal().Should().Be(6001050.00m);
        fields.GetProperty("prices").GetProperty("usd").GetDecimal().Should().Be(500m);
        fields.GetProperty("prices").GetProperty("uzs").GetDecimal().Should().Be(6001050m);
        fields.GetProperty("address").GetString().Should().Be("Sinov ko'chasi");
        fields.GetProperty("countryId").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("regionId").GetInt64().Should().Be(13);
        fields.GetProperty("cityId").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("districtId").GetInt64().Should().Be(196);
        fields.GetProperty("streetId").GetInt64().Should().Be(671668);
        fields.GetProperty("zoneId").GetInt64().Should().Be(674435);
        fields.GetProperty("metroId").GetInt64().Should().Be(12);
        fields.GetProperty("residentialComplexId").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("room").GetString().Should().Be("2");
        fields.GetProperty("lat").GetDecimal().Should().Be(41.326725m);
        fields.GetProperty("lng").GetDecimal().Should().Be(69.327202m);
        fields.GetProperty("square").GetDecimal().Should().Be(45.5m);
        fields.GetProperty("floor").GetInt32().Should().Be(2);
        fields.GetProperty("floorTotal").GetInt32().Should().Be(5);
        fields.GetProperty("isNewBuilding").GetBoolean().Should().BeFalse();
        fields.GetProperty("repair").GetString().Should().Be("sredniy");
        fields.GetProperty("foundation").GetString().Should().Be("blok");
        fields.GetProperty("userId").GetInt64().Should().Be(900);
        fields.GetProperty("moderationStatus").GetString().Should().Be("approved");
        fields.GetProperty("isActive").GetBoolean().Should().BeTrue();
        fields.GetProperty("isVip").GetBoolean().Should().BeFalse();
        fields.GetProperty("isPremium").GetBoolean().Should().BeTrue();
        fields.GetProperty("isUrgently").GetBoolean().Should().BeFalse();
        fields.GetProperty("createdAt").GetDateTimeOffset().Should().Be(capture.PublishedAtUtc!.Value);
        fields.GetProperty("updatedAt").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 11, 27, 15, 27, 55, 684, TimeSpan.Zero));
        fields.GetProperty("upAt").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 11, 27, 15, 15, 13, 228, TimeSpan.Zero));
        fields.GetProperty("expiredAt").GetDateTimeOffset().Should().Be(new DateTimeOffset(2027, 1, 11, 15, 15, 13, 228, TimeSpan.Zero));
        fields.GetProperty("urgentlyExpiredAt").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("verifiedExpiredAt").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("premiumExpiredAt").GetDateTimeOffset().Should().Be(new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero));
        fields.GetProperty("vipExpiredAt").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("views").GetInt32().Should().Be(34);
        fields.GetProperty("clicks").GetInt32().Should().Be(2);
        fields.GetProperty("favorites").GetInt32().Should().Be(0);
        var media = fields.GetProperty("media").EnumerateArray().ToArray();
        media.Should().HaveCount(2);
        media[0].GetProperty("id").GetInt64().Should().Be(8001);
        media[0].GetProperty("fileName").GetString().Should().Be("1001-a.jpg");
        media[1].GetProperty("url").GetString().Should().Be("https://api.uybor.uz/api/v1/media/n/1001-b.jpg");
        fields.GetProperty("imageUrls").EnumerateArray().Select(url => url.GetString())
            .Should().Equal(capture.Media.Select(item => item.Url));
        var attributes = fields.GetProperty("attributes");
        attributes.GetProperty("property.energyClass").GetString().Should().Be("B");
        attributes.GetProperty("property.extra").GetString().Should().Be("""{"kind":"synthetic"}""");
        envelope.GetRawText().Should().NotContain("isFavorite").And.NotContain("offsite.example");

        using var projection = JsonDocument.Parse(capture.ContentProjection);
        projection.RootElement.GetProperty("fields").GetProperty("views").ValueKind.Should().Be(JsonValueKind.Null);
        projection.RootElement.GetProperty("fields").GetProperty("clicks").ValueKind.Should().Be(JsonValueKind.Null);
        projection.RootElement.GetProperty("fields").GetProperty("repair").GetString().Should().Be("sredniy");
    }

    [Fact]
    public async Task Read_ShouldReadTimeAsTashkentTime_WhenOffsetIsMissing()
    {
        string local = Full.Replace("2026-11-27T15:15:13.229Z", "2026-11-27T20:15:13.229", StringComparison.Ordinal);

        var read = await Read(UyborSourceAdapter.RentCatalog, Page(10102, local));

        read.Captures.Single().PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 11, 27, 15, 15, 13, 229, TimeSpan.Zero));
    }

    [Fact]
    public async Task Read_ShouldChangeContentProjectionForListingEditsOnly_WhenCountersAlsoChange()
    {
        var original = (await Read(UyborSourceAdapter.RentCatalog, Page(1, Full))).Captures.Single();
        var viewed = (await Read(UyborSourceAdapter.RentCatalog,
            Page(1, Full.Replace("\"views\":34", "\"views\":35", StringComparison.Ordinal)))).Captures.Single();
        var repaired = (await Read(UyborSourceAdapter.RentCatalog,
            Page(1, Full.Replace("\"sredniy\"", "\"evro\"", StringComparison.Ordinal)))).Captures.Single();

        viewed.ContentProjection.Should().Be(original.ContentProjection);
        repaired.ContentProjection.Should().NotBe(original.ContentProjection);
    }

    [Fact]
    public async Task Read_ShouldLeaveRentPeriodNull_WhenItemIsForSale()
    {
        string item = Item(501, operation: "sale").Replace("\"month\"", "null", StringComparison.Ordinal);

        var capture = (await Read(UyborSourceAdapter.SaleCatalog, Page(1873, item))).Captures.Single();

        capture.Structured[0].GetProperty("offers").GetProperty("businessFunction").GetString().Should().EndWith("#Sell");
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        fields.GetProperty("operationType").GetString().Should().Be("sale");
        fields.GetProperty("pricePeriodUnit").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Theory]
    [InlineData(14, 7, "rent")]
    [InlineData(13, 8, "rent")]
    [InlineData(13, 7, "sale")]
    public async Task Read_ShouldSkipItem_WhenItIsNotATashkentApartmentOfTheCatalogOperation(
        int region,
        int category,
        string operation)
    {
        var read = await Read(UyborSourceAdapter.RentCatalog,
            Page(45, Item(301), Item(302, region, category, operation)));

        read.Captures.Select(capture => capture.ExternalKey).Should().Equal("301");
        read.Discovered.Should().ContainSingle();
    }

    [Theory]
    [InlineData("""{"results":[]}""")]
    [InlineData("""{"total":5,"results":{}}""")]
    [InlineData("""{"total":5,"results":[{"regionId":13}]}""")]
    [InlineData("<html></html>")]
    public async Task ReadAsync_ShouldFail_WhenResponseIsNotACatalogPage(string body)
    {
        var result = await _reader.ReadAsync(Document(UyborSourceAdapter.RentCatalog, body));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldFail_WhenResponseIsRedirectedToAnotherPage()
    {
        var document = Document(RentPage2, Page(45, Item(301))) with { RequestUrl = new Uri(UyborSourceAdapter.RentCatalog) };

        var result = await _reader.ReadAsync(document);

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Theory]
    [InlineData(UyborSourceAdapter.RentCatalog, true)]
    [InlineData(UyborSourceAdapter.SaleCatalog, true)]
    [InlineData("https://api.uybor.uz/api/v1/listings?page=4&limit=20&region__eq=13&category__eq=7&operationType__eq=sale", true)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=14&limit=20&page=1", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=8&region__eq=13&limit=20&page=1", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=daily&category__eq=7&region__eq=13&limit=20&page=1", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=100&page=1", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=0", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=1&order=views", false)]
    [InlineData("https://api.uybor.uz/api/v1/listings/1325961", false)]
    [InlineData("https://uybor.uz/listings/1325961", false)]
    [InlineData("http://api.uybor.uz/api/v1/listings?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=1", false)]
    public void IsAllowed_ShouldAllowOnlyTheTwoTashkentCatalogs(string url, bool allowed)
    {
        _reader.IsAllowed(new Uri(url)).Should().Be(allowed);
    }

    [Fact]
    public async Task DescribeConfiguration_ShouldPublishASchemaThatNamesEveryEnvelopeField()
    {
        var capture = (await Read(UyborSourceAdapter.RentCatalog, Page(1, Full))).Captures.Single();
        var schema = new UyborSourceAdapter().DescribeConfiguration(null!).SourceFieldsSchema!.In(null).GetProperty("properties");
        var declared = schema.GetProperty("fields").GetProperty("properties");

        schema.GetProperty("schema").GetProperty("const").GetString().Should().Be(UyborSourceFields.Schema);
        capture.Structured[1].GetProperty("sourceFields").GetProperty("fields").EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(declared.EnumerateObject().Select(property => property.Name));
        schema.GetProperty("fields").GetProperty("required").EnumerateArray().Select(name => name.GetString())
            .Should().BeEquivalentTo(declared.EnumerateObject().Select(property => property.Name));
        declared.GetProperty("imageUrls").GetProperty("maxItems").GetInt32().Should().Be(30);
        declared.GetProperty("description").GetProperty("maxLength").GetInt32().Should().Be(24000);
    }

    private async Task<CaptureReadResult> Read(string url, string body)
    {
        var result = await _reader.ReadAsync(Document(url, body));

        return result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
    }

    private static FetchedDocument Document(string url, string body)
    {
        var address = new Uri(url);
        return new()
        {
            RequestUrl = address, FinalUrl = address, Body = Encoding.UTF8.GetBytes(body), StatusCode = 200,
            ContentType = "application/json; charset=utf-8", FetchedAtUtc = new DateTimeOffset(2026, 11, 27, 19, 12, 37, TimeSpan.Zero),
        };
    }

    private static string Page(int total, params string[] items)
    {
        return $$"""{"total":{{total.ToString(CultureInfo.InvariantCulture)}},"results":[{{string.Join(",", items)}}]}""";
    }

    private static string Item(
        int id,
        int region = 13,
        int category = 7,
        string operation = "rent")
    {
        return Full
            .Replace("\"id\":1001", $"\"id\":{id.ToString(CultureInfo.InvariantCulture)}", StringComparison.Ordinal)
            .Replace("\"regionId\":13", $"\"regionId\":{region.ToString(CultureInfo.InvariantCulture)}", StringComparison.Ordinal)
            .Replace("\"categoryId\":7", $"\"categoryId\":{category.ToString(CultureInfo.InvariantCulture)}", StringComparison.Ordinal)
            .Replace("\"operationType\":\"rent\"", $"\"operationType\":\"{operation}\"", StringComparison.Ordinal);
    }

    private const string Full = """
        {"id":1001,"userId":900,"operationType":"rent","categoryId":7,"subCategoryId":null,
         "description":"Synthetic two-room flat for rent.\nNear a school.",
         "price":500,"priceCurrency":"usd","isPriceAuction":false,"priceType":"all","address":"Sinov ko'chasi",
         "countryId":null,"regionId":13,"cityId":null,"districtId":196,"streetId":671668,"zoneId":674435,"room":"2",
         "metroId":12,"lat":41.326725,"lng":69.327202,"pricePeriodUnit":"month","square":45.5,"floor":2,"floorTotal":5,
         "isNewBuilding":false,"repair":"sredniy","foundation":"blok","residentialComplexId":null,
         "createdAt":"2026-11-27T15:15:13.229Z","updatedAt":"2026-11-27T15:27:55.684Z",
         "media":[
           {"id":8001,"fileName":"1001-a.jpg","url":"https://api.uybor.uz/api/v1/media/n/1001-a.jpg"},
           {"id":8002,"fileName":"1001-b.jpg","url":"https://api.uybor.uz/api/v1/media/n/1001-b.jpg"},
           {"id":8003,"fileName":"1001-a.jpg","url":"https://api.uybor.uz/api/v1/media/n/1001-a.jpg"},
           {"id":8004,"fileName":"elsewhere.jpg","url":"https://offsite.example/elsewhere.jpg"}],
         "moderationStatus":"approved","isActive":true,"upAt":"2026-11-27T15:15:13.228Z","expiredAt":"2027-01-11T15:15:13.228Z",
         "urgentlyExpiredAt":null,"verifiedExpiredAt":null,"premiumExpiredAt":"2026-12-04T00:00:00.000Z","vipExpiredAt":null,
         "views":34,"clicks":2,"favorites":0,"isFavorite":false,"isVip":false,"isPremium":true,"isUrgently":false,
         "priceEquivalent":"6001050.00","prices":{"usd":500,"uzs":6001050},
         "energyClass":"B","extra":{"kind":"synthetic"}}
        """;
}
