using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

namespace ScfdAdapters.Tests.Unit.Sources.SalomUy;

public sealed class SalomUyCaptureReaderTests
{
    private const string Catalog = SalomUySourceAdapter.SaleCatalog;
    private const string Listing = "https://ikkilamchi.salomuy.uz/ru/prodazha/kvartira/1001";
    private readonly SalomUyCaptureReader _reader = new();

    [Fact]
    public async Task Catalog_ShouldOnlyFollowTheNextPageOfTheSameApartmentSearch()
    {
        string html = $$$"""
            <link rel="canonical" href="{{{Catalog}}}">
            <script type="application/ld+json">
            {"@type":"ItemList","numberOfItems":32,"itemListElement":[
                {"item":{"@type":"Product","url":"{{{Listing}}}","name":"Apartment one"}},
                {"item":{"@type":"Product","url":"{{{Listing}}}","name":"Repeated"}},
                {"item":{"@type":"Product","url":"https://other.example/ru/prodazha/kvartira/1002"}}
            ]}
            </script>
            <a href="/ru/tashkent/prodazha?page=2">All sales</a>
            <a href="{{{Catalog}}}?page=2&amp;sort=price">Filtered</a>
            <a href="{{{Catalog}}}?page=3">Third</a>
            <a href="{{{Catalog}}}?page=2">Next</a>
            """;

        var result = (await _reader.ReadAsync(Page(Catalog, html))).ValueOrThrow();

        result.Discovered.Select(item => item.Url).Should().Equal(Listing, Catalog + "?page=2");
        result.Discovered[0].ExternalKey.Should().Be("1001");
        result.Discovered[1].IsListing.Should().BeTrue();
        result.IsComplete.Should().BeFalse();
    }

    [Fact]
    public async Task Listing_ShouldRetainTheOriginalUrlAndTheFullOrderedGallery()
    {
        var result = (await _reader.ReadAsync(Page(Listing, Detail))).ValueOrThrow();
        var capture = result.Captures.Should().ContainSingle().Which;
        var fields = capture.Structured[1].GetProperty("sourceFields").GetProperty("fields");

        capture.ExternalKey.Should().Be("1001");
        capture.Url.Should().Be(Listing);
        capture.PublishedAtUtc.Should().BeNull();
        capture.Media.Select(photo => photo.Url).Should().Equal(
            "https://img.uysalom.uz/one.webp", "https://img.uysalom.uz/wide/two.webp", "https://img.uysalom.uz/wide/three.webp");
        fields.GetProperty("roomCount").GetInt32().Should().Be(3);
        fields.GetProperty("areaSquareMetres").GetDecimal().Should().Be(74.5m);
        fields.GetProperty("floor").GetInt32().Should().Be(4);
        fields.GetProperty("buildingFloors").GetInt32().Should().Be(9);
        fields.GetProperty("publishedOn").GetString().Should().Be("2026-11-28");
        fields.GetProperty("district").GetString().Should().Be("Мирабадский район");
        fields.GetProperty("priceAmount").GetDecimal().Should().Be(68000);
        var schema = SalomUyListingFields.JsonSchema.GetProperty("properties");
        fields.EnumerateObject().Select(field => field.Name).Should().BeEquivalentTo(
            schema.GetProperty("fields").GetProperty("properties").EnumerateObject().Select(field => field.Name));
    }

    [Fact]
    public async Task Reader_ShouldRejectAccessChallengesAndUnexpectedCatalogOrListingPages()
    {
        var challenge = Page(Catalog, "<form id='challenge-form'></form>") with { StatusCode = 403 };
        var wrongPage = Page(Catalog + "?page=2", $"<link rel='canonical' href='{Catalog}'>");
        var outsideTashkent = Page(Listing, Detail.Replace("Ташкент, Мирабадский район", "Самарканд, Сиабский район", StringComparison.Ordinal));

        (await _reader.ReadAsync(challenge)).Should().BeOfType<Result<CaptureReadResult>.Failure>();
        (await _reader.ReadAsync(wrongPage)).Should().BeOfType<Result<CaptureReadResult>.Failure>();
        (await _reader.ReadAsync(outsideTashkent)).Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    private static FetchedDocument Page(string url, string html)
    {
        return new()
        {
            RequestUrl = new Uri(url), FinalUrl = new Uri(url), Body = Encoding.UTF8.GetBytes(html),
            StatusCode = 200, ContentType = "text/html; charset=utf-8",
            FetchedAtUtc = new DateTimeOffset(2026, 11, 28, 7, 0, 0, TimeSpan.Zero),
        };
    }

    private const string Detail = $$$"""
        <link rel="canonical" href="{{{Listing}}}">
        <script type="application/ld+json">
        {"@type":"Product","url":"{{{Listing}}}","name":"Fixture apartment","description":"A corner apartment.",
         "image":["https://img.uysalom.uz/one.webp"],"offers":{"@type":"Offer","price":"68000","priceCurrency":"USD"}}
        </script>
        <div>
            <div class="styles_item__abc"><picture><img src="https://img.uysalom.uz/wide/one.webp"></picture></div>
            <div class="styles_item__abc"><picture><img src="https://img.uysalom.uz/wide/two.webp"></picture></div>
            <div class="styles_item__abc"><picture><img src="https://img.uysalom.uz/wide/three.webp"></picture></div>
        </div>
        <h1>3-комн. квартира, 74,5&nbsp;м², 4/9 этаж</h1>
        <span>Размещено 28.11.2026</span>
        <div><h2>Расположение</h2><p>Ташкент, Мирабадский район, Центральная улица</p></div>
        <div><h2>О&nbsp;квартире</h2><div><p>Общая площадь</p><span>74,5&nbsp;м²</span></div><div><p>Этаж</p><span>4 из 9</span></div></div>
        <picture><img src="https://img.uysalom.uz/suggested.webp"></picture>
        """;
}
