using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Realting;
using static ScfdAdapters.Tests.Unit.Sources.Realting.RealtingFixtures;

namespace ScfdAdapters.Tests.Unit.Sources.Realting;

public sealed class RealtingCaptureReaderTests
{
    private readonly RealtingCaptureReader _reader = new();

    [Fact]
    public async Task Discover_ShouldListDistinctCardsOfTheCatalogsDealAndTheNextPageOfTheSameCatalog()
    {
        var result = await _reader.ReadAsync(Page(RealtingSourceAdapter.SaleCatalog, SaleCatalogPage));

        var read = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://realting.uz/property/11", ExternalKey = "11", Title = "Квартира 2 комнаты" },
            new DiscoveredUrl { Url = "https://realting.uz/property/12", ExternalKey = "12", Title = "Дом 5 комнат" },
            new DiscoveredUrl { Url = RealtingSourceAdapter.SaleCatalog + "?page=2", IsListing = true });
        read.Captures.Should().BeEmpty();
        read.IsComplete.Should().BeFalse();
    }

    [Fact]
    public async Task Discover_ShouldFollowQueryPagingFromAMiddlePage()
    {
        var result = await _reader.ReadAsync(Page(RealtingSourceAdapter.RentCatalog + "?page=2", RentCatalogSecondPage));

        result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://realting.uz/property-to-rent/21", ExternalKey = "21", Title = "Офис 120 м²" },
            new DiscoveredUrl { Url = RealtingSourceAdapter.RentCatalog + "?page=3", IsListing = true });
    }

    [Fact]
    public async Task Discover_ShouldStopAtTheLastPage()
    {
        var result = await _reader.ReadAsync(Page(RealtingSourceAdapter.RentCatalog + "?page=138", RentCatalogLastPage));

        result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Discovered.Should().Equal(
            new DiscoveredUrl { Url = "https://realting.uz/property-to-rent/31", ExternalKey = "31", Title = "Склад" });
    }

    [Fact]
    public async Task Discover_ShouldRejectAPageWithoutCards()
    {
        var result = await _reader.ReadAsync(Page(RealtingSourceAdapter.RentCatalog + "?page=139", EmptyCatalogPage));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task Read_ShouldKeepEveryPublishedFieldOfASaleAd()
    {
        var result = await _reader.ReadAsync(Page(SaleAd, SaleDetail));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Should().ContainSingle().Subject;
        capture.ExternalKey.Should().Be("1001");
        capture.Url.Should().Be(SaleAd);
        capture.OriginKey.Should().Be("realting.uz:property:1001");
        capture.Locale.Should().Be("ru");
        capture.PublishedAtUtc.Should().BeNull();
        capture.Media.Select(media => (media.Url, media.Position)).Should().Equal(
            ("https://static2.realting.com/uploads/images/aa1/one.webp", 0), ("https://static2.realting.com/uploads/images/aa2/two.webp", 1));

        var metadata = capture.Structured[1];
        metadata.GetProperty("source").GetString().Should().Be("realting-uz");
        var envelope = metadata.GetProperty("sourceFields");
        envelope.GetProperty("schema").GetString().Should().Be(RealtingSourceFields.Schema);
        envelope.GetProperty("parserVersion").GetString().Should().Be("realting-html@1");
        capture.ContentProjection.Should().Be(envelope.GetRawText());

        var fields = envelope.GetProperty("fields");
        Text(fields, "externalId").Should().Be("1001");
        Text(fields, "url").Should().Be(SaleAd);
        Text(fields, "locale").Should().Be("ru");
        Text(fields, "dealType").Should().Be("sale");
        Text(fields, "listingCategory").Should().Be("sale");
        Text(fields, "propertyKind").Should().Be("apartment");
        Text(fields, "schemaType").Should().Be("Apartment");
        Text(fields, "title").Should().Be("Квартира 3 комнаты 70 м²");
        Text(fields, "description").Should().Be("ПРОДАЁТСЯ КВАРТИРА\n\n• Комнат: 3\n• Этаж: 2\n\nС мебелью и техникой.");
        Text(fields, "priceText").Should().Be("$104 500");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(104499m);
        Text(fields, "currency").Should().Be("USD");
        fields.GetProperty("pricePeriodText").ValueKind.Should().Be(JsonValueKind.Null);
        Map(fields.GetProperty("priceByCurrency")).Should().Equal(new Dictionary<string, string>
        {
            ["EUR"] = "€95 262", ["RUB"] = "8,58 млн ₽", ["USD"] = "$104 500", ["UZS"] = "1,25 млрд сум",
        });
        Text(fields, "pricePerSquareMetreText").Should().Be("$1 493/м²");
        fields.GetProperty("pricePerSquareMetreUsd").GetDecimal().Should().Be(1493m);
        var history = fields.GetProperty("priceHistory").EnumerateArray().ToArray();
        history.Select(point => (Text(point, "date"), Text(point, "dateText"), Text(point, "priceText"), point.GetProperty("amountUsd").GetDecimal()))
            .Should().Equal(("2026-11-27", "27.11.2026", "$104 500", 104500m), ("2026-11-25", "25.11.2026", "$104 623", 104623m));
        Map(history[1].GetProperty("priceByCurrency")).Should().Equal(new Dictionary<string, string> { ["USD"] = "$104 623", ["UZS"] = "1,26 млрд сум" });
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(70m);
        fields.GetProperty("livingAreaSquareMetres").GetDecimal().Should().Be(48.5m);
        fields.GetProperty("roomCount").GetInt32().Should().Be(3);
        fields.GetProperty("bedroomCount").GetInt32().Should().Be(2);
        fields.GetProperty("bathroomCount").GetInt32().Should().Be(1);
        fields.GetProperty("floor").GetInt32().Should().Be(2);
        fields.GetProperty("buildingFloors").GetInt32().Should().Be(4);
        fields.GetProperty("yearBuilt").GetInt32().Should().Be(2015);
        Text(fields, "countryCode").Should().Be("UZ");
        Text(fields, "country").Should().Be("Узбекистан");
        Text(fields, "city").Should().Be("Ташкент");
        Text(fields, "district").Should().Be("Юнусабадский район");
        Text(fields, "streetAddress").Should().Be("Fixture street, 7");
        Text(fields, "metro").Should().Be("Fixture station (~ 1000 м)");
        Text(fields, "addressLine").Should().Be("Узбекистан, Ташкент");
        fields.GetProperty("latitude").GetDouble().Should().Be(41.31);
        fields.GetProperty("longitude").GetDouble().Should().Be(69.28);
        Text(fields, "locationId").Should().Be("4242");
        Text(fields, "sellerType").Should().Be("Агентство");
        Text(fields, "sellerName").Should().Be("Fixture Realty");
        Text(fields, "sellerUrl").Should().Be("https://realting.uz/agencies/fixture-realty");
        Text(fields, "sellerLanguages").Should().Be("Русский, Oʻzbekcha");
        Text(fields, "agencyReference").Should().Be("CRM-77");
        Text(fields, "promotionLabel").Should().Be("Premium");
        fields.GetProperty("imageUrls").EnumerateArray().Select(image => image.GetString()).Should()
            .Equal(capture.Media.Select(media => media.Url));
        fields.GetProperty("features").EnumerateArray().Select(feature => feature.GetString()).Should().Equal("Балкон");
        Map(fields.GetProperty("attributes")).Should().Equal(new Dictionary<string, string>
        {
            ["Ориентир"] = "Fixture landmark", ["Параметры здания: Ремонт"] = "Требуется", ["Ремонт"] = "Евроремонт",
        });

        var product = capture.Structured[0];
        Text(product, "@type").Should().Be("Product");
        product.GetProperty("offers").GetProperty("price").GetDecimal().Should().Be(104499m);
        Text(product.GetProperty("offers").GetProperty("seller"), "name").Should().Be("Fixture Realty");
        product.GetProperty("location").GetProperty("geo").GetProperty("latitude").GetDouble().Should().Be(41.31);
    }

    [Fact]
    public async Task Read_ShouldReadARentalAdFromItsPageWhenItCarriesNoPropertyJsonLd()
    {
        var result = await _reader.ReadAsync(Page(RentAd, RentDetail));

        var capture = result.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Should().ContainSingle().Subject;
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");
        Text(fields, "dealType").Should().Be("longTermRent");
        Text(fields, "listingCategory").Should().Be("long-term-rental");
        Text(fields, "propertyKind").Should().Be("office");
        fields.GetProperty("schemaType").ValueKind.Should().Be(JsonValueKind.Null);
        Text(fields, "description").Should().Be("Офис на первом этаже.");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(1800m);
        fields.GetProperty("priceAmount").GetRawText().Should().Be("1800");
        Text(fields, "currency").Should().Be("USD");
        Text(fields, "pricePeriodText").Should().Be("в месяц");
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(1200m);
        fields.GetProperty("floor").GetInt32().Should().Be(1);
        fields.GetProperty("latitude").GetDouble().Should().Be(41.28114);
        fields.GetProperty("longitude").GetDouble().Should().Be(69.28768);
        fields.GetProperty("countryCode").ValueKind.Should().Be(JsonValueKind.Null);
        fields.GetProperty("priceHistory").GetArrayLength().Should().Be(0);
        fields.GetProperty("imageUrls").GetArrayLength().Should().Be(0);
        Map(fields.GetProperty("attributes")).Should().BeEmpty();
        capture.OriginKey.Should().Be("realting.uz:property:2002");
    }

    [Theory]
    [InlineData("<div class=\"fs-small color-dark\">Город</div><div>Ташкент</div>", "<div class=\"fs-small color-dark\">Город</div><div>Самарканд</div>")]
    [InlineData("\"item_category\": \"sale\\/apartment\"", "\"item_category\": \"long-term-rental\\/apartment\"")]
    [InlineData("<a href=\"https://realting.uz/property\">Жилая</a>", "<a href=\"https://realting.uz/property-to-rent\">Аренда</a>")]
    [InlineData("class=\"newb-object pt-xl\" data-id=\"1001\"", "class=\"newb-object pt-xl\" data-id=\"1002\"")]
    [InlineData("<meta property=\"og:url\" content=\"https://realting.uz/property/1001\">", "<meta property=\"og:url\" content=\"https://realting.uz/property/1002\">")]
    public async Task Read_ShouldRejectAPageOutsideTashkentOrNotTheRequestedListing(string published, string altered)
    {
        string page = SaleDetail.Replace(published, altered, StringComparison.Ordinal);
        page.Should().NotBe(SaleDetail);

        var result = await _reader.ReadAsync(Page(SaleAd, page));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task Read_ShouldRejectAnAdWithoutATitle()
    {
        string page = SaleDetail.Replace("Квартира 3 комнаты 70 м² </h1>", "</h1>", StringComparison.Ordinal)
            .Replace("\"name\":\"Квартира 3 комнаты 70 м² Ташкент, Узбекистан\",", "", StringComparison.Ordinal);
        page.Should().NotBe(SaleDetail);

        var result = await _reader.ReadAsync(Page(SaleAd, page));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task Read_ShouldRejectARedirectToAnotherListing()
    {
        var result = await _reader.ReadAsync(Page(SaleAd, SaleDetail, requestUrl: "https://realting.uz/property/1000"));

        result.Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Theory]
    [InlineData("https://realting.uz/tashkent", true)]
    [InlineData("https://realting.uz/tashkent?page=2", true)]
    [InlineData("https://realting.uz/tashkent/property-to-rent?page=3", true)]
    [InlineData("https://realting.uz/property/4032963", true)]
    [InlineData("https://realting.uz/property-to-rent/3974744", true)]
    [InlineData("https://realting.uz/tashkent?sort=price_usd", false)]
    [InlineData("https://realting.uz/tashkent?page=0", false)]
    [InlineData("https://realting.uz/property/4032963?complaint=1", false)]
    [InlineData("https://realting.uz/property/4032963/pdf-preview", false)]
    [InlineData("https://realting.uz/property/cheap", false)]
    [InlineData("https://realting.uz/uz/property/4032963", false)]
    [InlineData("https://realting.uz/short-term-rental/123", false)]
    [InlineData("https://realting.uz/tashkent/apartments", false)]
    [InlineData("http://realting.uz/property/4032963", false)]
    [InlineData("https://realting.com/property/4032963", false)]
    public void Allows_ShouldAdmitOnlyTheTashkentCatalogsAndPropertyPages(string url, bool allowed)
    {
        _reader.IsAllowed(new Uri(url)).Should().Be(allowed);
    }

    [Fact]
    public void JsonSchema_ShouldDescribeEveryEnvelopeField()
    {
        var schema = RealtingSourceFields.JsonSchema;
        schema.GetProperty("properties").GetProperty("schema").GetProperty("const").GetString().Should().Be("realting.ad.v1");

        var fields = schema.GetProperty("properties").GetProperty("fields");
        var declared = fields.GetProperty("properties").EnumerateObject().Select(property => property.Name).ToArray();
        fields.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal(declared);
        declared.Should().Contain(new[] { "priceHistory", "attributes", "imageUrls", "latitude", "sellerName", "propertyKind" });
        fields.GetProperty("properties").GetProperty("imageUrls").GetProperty("maxItems").GetInt32().Should().Be(100);
        fields.GetProperty("properties").GetProperty("title").GetProperty("maxLength").GetInt32().Should().Be(500);
        fields.GetProperty("properties").GetProperty("attributes").GetProperty("maxProperties").GetInt32().Should().Be(60);
    }

    private static string? Text(JsonElement node, string name)
    {
        return node.GetProperty(name).GetString();
    }

    private static Dictionary<string, string> Map(JsonElement node)
    {
        return node.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString()!);
    }
}
