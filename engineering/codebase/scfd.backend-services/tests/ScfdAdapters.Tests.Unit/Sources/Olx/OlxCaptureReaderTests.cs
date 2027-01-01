using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace ScfdAdapters.Tests.Unit.Sources.Olx;

/// <summary>Pins the ported OLX behaviors and guards identity, saved filters and inconclusive availability.</summary>
public sealed class OlxCaptureReaderTests
{
    private const string Ad = "https://www.olx.uz/d/oz/obyavlenie/desk-IDAb12.html";
    private const string Search = "https://www.olx.uz/oz/nedvizhimost/kvartiry/tashkent/?search%5Bfilter_float_price%3Ato%5D=10000000&q=desk";
    private const string CatalogPrefix = """
        <form data-testid="listing-filters-form">
          <div data-testid="listing-grid"><div><a href="/d/obyavlenie/desk-IDAb12.html">Desk</a></div>
            <a href="/d/obyavlenie/chair-IDCd34.html">Chair</a>
          </div>
          <section><div data-testid="pagination-wrapper"><ul data-testid="pagination-list">
            <a data-testid="pagination-forward" href="?page=2">Next</a>
          </ul></div>
        """;

    [Fact]
    public async Task CatalogPrefix_ShouldPreserveTheWholePageDiscovery_AndContinuation()
    {
        var reader = new OlxCaptureReader();
        var body = Encoding.UTF8.GetBytes(CatalogPrefix);
        reader.IsPrefixAllowed(new Uri(Search)).Should().BeTrue();
        reader.IsPrefixAllowed(new Uri(Ad)).Should().BeFalse();
        reader.ShouldStopReading(new Uri(Search), body, body.Length - 3).Should().BeTrue("the wrapper close can span reads");

        var prefix = (await reader.ReadAsync(Document(CatalogPrefix, Search))).ValueOrThrow();
        var full = (await reader.ReadAsync(Document(CatalogPrefix + """
            </section></form><script>window.__PRERENDERED_STATE__ = {"other":"hydration"};</script>
            """, Search))).ValueOrThrow();

        prefix.Discovered.Should().Equal(full.Discovered);
        prefix.Discovered.Where(item => !item.IsListing).Should().HaveCount(2);
        prefix.Discovered.Single(item => item.IsListing).Url.Should().EndWith("&page=2");
        prefix.IsComplete.Should().BeFalse();
    }

    [Theory]
    [InlineData("</ul></div>", "</ul>")]
    [InlineData("</ul></div>", "</ul><script>let text = '</ul></div>';</script>")]
    [InlineData("</div>\n  <section>", "<section>")]
    [InlineData("data-testid=\"pagination-forward\"", "data-testid=\"pagination-forward\" aria-disabled=\"true\"")]
    [InlineData("href=\"?page=2\"", "href=\"?page=1\"")]
    [InlineData("data-testid=\"listing-filters-form\"", "data-testid=\"different-form\"")]
    [InlineData("<form", "<div data-testid=\"no-results\"></div><form")]
    public void CatalogPrefix_ShouldContinueReading_WhenItsMarkupIsInconclusive(string before, string after)
    {
        string changed = CatalogPrefix.Replace(before, after, StringComparison.Ordinal);
        changed.Should().NotBe(CatalogPrefix);
        var reader = new OlxCaptureReader();

        reader.ShouldStopReading(new Uri(Search), Encoding.UTF8.GetBytes(changed), 0).Should().BeFalse();
    }

    [Theory]
    [InlineData("http://www.olx.uz/oz/")]
    [InlineData("https://olx.uz.evil.test/oz/")]
    [InlineData("https://user:password@www.olx.uz/oz/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("https://www.olx.uz:8443/")]
    [InlineData("https://www.olx.uz/myaccount/")]
    [InlineData("https://www.olx.uz/api/offers/")]
    [InlineData("https://www.olx.uz/oz/chat/")]
    public void CanRead_ShouldRejectNonpublicRoutes(string url)
    {
        new OlxCaptureReader().CanRead(Document("<html />", url)).Should().BeFalse();
    }

    [Fact]
    public async Task Discover_ShouldDeduplicateIdsAcrossLocales_AndPreserveOmittedFilters()
    {
        const string html =
            """
            <div data-testid="listing-grid">
              <a href="/d/obyavlenie/desk-IDAb12.html?reason=promoted">Desk</a>
              <a href="/oz/d/elon/other-slug-IDAb12.html">Desk copy</a>
              <a href="https://evil.test/d/obyavlenie/desk-IDQ7.html">Other</a>
            </div>
            <a rel="next" href="?page=2">Next</a>
            """;

        CaptureReadResult read = (await new OlxCaptureReader().ReadAsync(Document(html, Search))).ValueOrThrow();

        read.Discovered.Should().HaveCount(2);
        read.Discovered.Single(item => !item.IsListing).Url.Should().Be("https://www.olx.uz/d/obyavlenie/desk-IDAb12.html");
        string next = read.Discovered.Single(item => item.IsListing).Url;
        Uri.UnescapeDataString(next).Should().Contain("search[filter_float_price:to]=10000000").And.Contain("q=desk").And.Contain("page=2");
        read.IsComplete.Should().BeFalse();
    }

    [Theory]
    [InlineData("?page=1")]
    [InlineData("?page=0")]
    [InlineData("?page=2&page=3")]
    [InlineData("?page=2&q=car")]
    [InlineData("?page=2&search%5Bfilter_float_price%3Ato%5D=99999999")]
    [InlineData("/oz/transport/?page=2")]
    [InlineData("https://evil.test/oz/?page=2")]
    [InlineData("/d/obyavlenie/other-IDQ7.html")]
    public async Task Discover_ShouldRejectCyclesAndFilterOrHostChanges(string next)
    {
        string html = $"<div data-testid='listing-grid'><a href='{Ad}'>Desk</a></div><a rel='next' href='{next}'>Next</a>";

        CaptureReadResult read = (await new OlxCaptureReader().ReadAsync(Document(html, Search))).ValueOrThrow();

        read.Discovered.Should().ContainSingle().Which.IsListing.Should().BeFalse();
    }

    [Fact]
    public async Task Discover_ShouldNotTreatAnUnrecognizedPageAsAnEmptySearch()
    {
        var reader = new OlxCaptureReader();

        (await reader.ReadAsync(Document("<h1>Site updated</h1>", Search))).IsSuccess.Should().BeFalse();

        CaptureReadResult empty = (await reader.ReadAsync(Document("<div data-testid='no-results'>No results</div><div data-testid='listing-grid'><a href='" + Ad + "'>Recommended ad outside the search</a></div>", Search))).ValueOrThrow();

        empty.Discovered.Should().BeEmpty();
        empty.IsComplete.Should().BeFalse();
    }

    [Theory]
    [InlineData("/d/obyavlenie/desk-IDAb12.html")]
    [InlineData("/d/oz/obyavlenie/desk-IDAb12.html")]
    [InlineData("/d/ru/obyavlenie/desk-IDAb12.html")]
    [InlineData("/oz/d/elon/desk-IDAb12.html")]
    public async Task Read_ShouldUseTheAdIdAcrossLocaleAndSlugChanges(string path)
    {
        string url = "https://www.olx.uz" + path;
        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(Visible(), url))).ValueOrThrow().Captures.Single();

        capture.ExternalKey.Should().Be("Ab12");
        capture.OriginKey.Should().Be("olx.uz:ad:Ab12");
        capture.Url.Should().Be(url);
    }

    [Fact]
    public async Task Read_ShouldMapTheListingIntoPublicScfd_AndRetainItsInitialFields()
    {
        string html = Visible() + Product() + Native("2026-10-08T21:26:22+05:00", "2026-10-26T05:01:46+05:00");
        var reader = new OlxCaptureReader();
        Capture capture = (await reader.ReadAsync(Document(html))).ValueOrThrow().Captures.Single();
        PostEnvelope post = (await new RulesPostExtractor().ExtractAsync(capture, new())).ValueOrThrow();

        capture.PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 10, 8, 16, 26, 22, TimeSpan.Zero));
        post.Type.Should().Be(PostType.Listing);
        post.Title.Should().Be("Oak desk");
        post.Text.Should().Contain("Full description.\nSecond paragraph.");
        post.Prices.Should().ContainSingle().Which.Amount.Should().Be(700);
        post.Prices[0].Currency.Should().Be("USD");
        post.Prices[0].RoleType.Should().Be(PriceRoleType.Listed);
        post.Author!.Name.Should().Be("Public seller");
        post.Contacts.Should().ContainSingle().Which.Value.Should().Be("+998712051414");
        post.Extras["source"].GetProperty("fields").GetProperty("attributes").GetProperty("Condition").GetString().Should().Be("Used");
        post.Extras["source"].GetProperty("fields").GetProperty("lastRefreshTime").GetString().Should().Be("2026-10-26T05:01:46+05:00");
        post.Extras.ContainsKey("event").Should().BeFalse();
    }

    [Fact]
    public async Task Read_ShouldKeepOnePublishedPhotoPerCdnFile_AndExcludeRecommendations()
    {
        string html = Visible() +
            """
            <img data-testid="swiper-image" src="https://frankfurt.apollo.olxcdn.com/v1/files/desk-UZ/image;s=120x120">
            <meta property="og:image" content="https://frankfurt.apollo.olxcdn.com/v1/files/desk-UZ/image">
            <div data-testid="listing-grid"><img data-testid="swiper-image" src="https://frankfurt.apollo.olxcdn.com/v1/files/unrelated-UZ/image"></div>
            <img data-testid="swiper-image" src="https://evil.test/photo.jpg">
            """;

        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();

        capture.Media.Should().ContainSingle().Which.Url.Should().Be("https://frankfurt.apollo.olxcdn.com/v1/files/desk-UZ/image");
    }

    [Fact]
    public async Task Read_ShouldKeepTheFullNativeGallery_WhenThePageShowsOnlyItsCover()
    {
        const string cover = "https://frankfurt.apollo.olxcdn.com/v1/files/cover-UZ/image";
        const string second = "https://frankfurt.apollo.olxcdn.com/v1/files/second-UZ/image;s=1000x750";
        const string third = "https://frankfurt.apollo.olxcdn.com/v1/files/third-UZ/image;s=1000x750";
        string state = JsonSerializer.Serialize(new
        {
            ad = new { ad = new { id = 1234, url = Ad, photos = new[] { cover + ";s=1000x750", second, third, "https://evil.test/photo.jpg" } } },
        });
        string html = Visible() + $"<img data-testid='swiper-image' src='{cover}'>"
            + "<script>window.__PRERENDERED_STATE__=" + JsonSerializer.Serialize(state) + ";</script>";

        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();
        PostEnvelope post = (await new RulesPostExtractor().ExtractAsync(capture, new())).ValueOrThrow();

        capture.Media.Select(photo => photo.Url).Should().Equal(cover, second, third);
        capture.Media.Select(photo => photo.Position).Should().Equal(0, 1, 2);
        post.Media.Select(photo => photo.Url).Should().Equal(cover, second, third);
        post.Flags.Should().Contain("source_warning:photos_incomplete");
    }

    [Fact]
    public async Task Read_ShouldMatchGalleryPhotosAcrossContentSourceAndDeliveryHosts()
    {
        const string cover = "https://frankfurt.apollo.olxcdn.com/v1/files/cover-UZ/image";
        const string native = "https://img.olx.uz/v1/files/cover-UZ/image;s=1000x750";
        string state = JsonSerializer.Serialize(new { ad = new { ad = new { id = 1234, url = Ad, photos = new[] { native } } } });
        string html = Visible() + $"<img data-testid='swiper-image' src='{cover}'>"
            + "<script>window.__PRERENDERED_STATE__=" + JsonSerializer.Serialize(state) + ";</script>";

        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();

        capture.Media.Should().ContainSingle().Which.Url.Should().Be(cover);
        capture.Warnings.Should().NotContain("photos_incomplete");
    }

    [Fact]
    public async Task Read_ShouldPreservePartialDataAndLeaveRelativePublicationTimeUnknown()
    {
        Capture capture = (await new OlxCaptureReader().ReadAsync(Document("<div data-testid='offer_title'><h4>Desk</h4></div><span data-testid='ad-posted-at'>Today 10:00</span>"))).ValueOrThrow().Captures.Single();

        capture.PublishedAtUtc.Should().BeNull();
        capture.Warnings.Should().Contain("publication_time_unresolved").And.Contain("price_not_extracted");
        capture.Structured[1].GetProperty("sourceFields").GetProperty("fields").GetProperty("postedAtText").GetString().Should().Be("Today 10:00");
    }

    [Fact]
    public async Task Read_ShouldNotTurnANegotiableZeroPlaceholderIntoAFreeOffer()
    {
        string html = Visible().Replace("700 USD", "Цена договорная", StringComparison.Ordinal)
            + Product().Replace("\"price\":700", "\"price\":0", StringComparison.Ordinal);
        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();
        PostEnvelope post = (await new RulesPostExtractor().ExtractAsync(capture, new())).ValueOrThrow();

        post.Prices.Should().BeEmpty();
        capture.Warnings.Should().Contain("price_not_extracted");
        post.Extras["source"].GetProperty("fields").GetProperty("originalProduct").GetProperty("offers").GetProperty("price").GetInt32().Should().Be(0);
    }

    [Fact]
    public async Task Read_ShouldExcludeRefreshAndExpiryTimesFromContentHashing()
    {
        var reader = new OlxCaptureReader();
        string firstHtml = Visible() + Product("2026-10-26") + Native("2026-10-08T21:26:22+05:00", "2026-10-26T05:01:46+05:00");
        string secondHtml = Visible() + Product("2026-10-27") + Native("2026-10-08T21:26:22+05:00", "2026-10-27T05:01:46+05:00");
        Capture first = (await reader.ReadAsync(Document(firstHtml))).ValueOrThrow().Captures.Single();
        Capture second = (await reader.ReadAsync(Document(secondHtml))).ValueOrThrow().Captures.Single();

        second.ContentProjection.Should().Be(first.ContentProjection);
        second.Structured[0].GetProperty("offers").GetProperty("priceValidUntil").GetString().Should().Be("2026-10-27");
    }

    [Fact]
    public async Task Read_ShouldKeepPublishedCategoryAndVersionNativeListingFacts()
    {
        const string categoryPath = "/nedvizhimost/kvartiry/arenda-dolgosrochnaya";
        const string links = """
            <nav data-testid="breadcrumbs">
                <a href="/nedvizhimost/">Real estate</a>
                <a href="/nedvizhimost/kvartiry/arenda-dolgosrochnaya/">Long-term apartment rental</a>
                <a href="https://evil.test/nedvizhimost/kvartiry/other/deeper/">Unrelated</a>
            </nav>
            """;
        string markup = Visible() + links;
        var reader = new OlxCaptureReader();

        async Task<Capture> Read(int floor, int viewCount)
        {
            return (await reader.ReadAsync(Document(markup + NativeWithPropertyFacts(floor, viewCount)))).ValueOrThrow().Captures.Single();
        }

        Capture original = await Read(3, 10);
        Capture viewed = await Read(3, 25);
        Capture changed = await Read(4, 25);
        JsonElement source = changed.Structured[1].GetProperty("sourceFields");
        JsonElement fields = source.GetProperty("fields");
        JsonElement schema = new OlxSourceAdapter().DescribeConfiguration(null!).SourceFieldsSchema!.Value.GetProperty("properties");
        var declaredFields = schema.GetProperty("fields").GetProperty("properties").EnumerateObject()
            .Select(property => property.Name).ToHashSet(StringComparer.Ordinal);

        source.GetProperty("schema").GetString().Should().Be(schema.GetProperty("schema").GetProperty("const").GetString());
        source.GetProperty("parserVersion").GetString().Should().Be("olx-html@2");
        fields.GetProperty("categoryPath").GetString().Should().Be(categoryPath);
        fields.GetProperty("params")[0].GetProperty("value").GetInt32().Should().Be(4);
        fields.EnumerateObject().Select(property => property.Name).Should().OnlyContain(name => declaredFields.Contains(name));
        viewed.ContentProjection.Should().Be(original.ContentProjection);
        changed.ContentProjection.Should().NotBe(original.ContentProjection);
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", true, true, "")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", false, true, "images")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", true, false, "price")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/", false, false, "images,price")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/toshkent-oblast/", false, false, "images,price")]
    [InlineData("/oz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", false, false, "images,price")]
    [InlineData("/ru/nedvizhimost/kvartiry/arenda-dolgosrochnaya/", false, false, "images,price")]
    [InlineData("/oz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/", false, false, "images,price")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/", false, false, "")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/tashkent/", false, false, "")]
    [InlineData("/oz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/kvartiry_arenda/tashkent/", false, false, "")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/", false, false, "")]
    [InlineData("/oz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/tashkent/", false, false, "")]
    [InlineData("/nedvizhimost/kvartiry/prodazha/tashkent/", false, false, "")]
    [InlineData("/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/", false, false, "")]
    public async Task MissingFields_ShouldNameImagesAndPrice_OnlyInACategoryThatAlwaysCarriesThem(
        string path,
        bool photo,
        bool price,
        string expected)
    {
        var reader = new OlxCaptureReader();
        string markup = "<div data-testid='offer_title'><h4>Flat</h4></div><div data-testid='ad_description'><div>Two rooms</div></div>"
            + $"<nav data-testid='breadcrumbs'><a href='{path}'>Category</a></nav>"
            + (photo ? "<img data-testid='swiper-image' src='https://frankfurt.apollo.olxcdn.com/v1/files/a/image'>" : "")
            + (price ? "<div data-testid='ad-price-container'><h3>700 USD</h3></div>" : "");

        Capture capture = (await reader.ReadAsync(Document(markup))).ValueOrThrow().Captures.Single();

        string.Join(',', reader.MissingFields(capture)).Should().Be(expected);
    }

    [Theory]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/",
        "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/yunusabad/")]
    [InlineData("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/",
        "/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda/")]
    public async Task MissingFields_ShouldNameNothing_ForARoomsAdThatAlsoLinksItsParentWithALocation(string first, string second)
    {
        var reader = new OlxCaptureReader();
        string markup = "<div data-testid='offer_title'><h4>Room</h4></div><div data-testid='ad_description'><div>One room</div></div>"
            + $"<nav data-testid='breadcrumbs'><a href='{first}'>First</a><a href='{second}'>Second</a></nav>";

        Capture capture = (await reader.ReadAsync(Document(markup))).ValueOrThrow().Captures.Single();

        capture.Structured[1].GetProperty("sourceFields").GetProperty("fields").GetProperty("categoryPath").GetString()
            .Should().Be("/nedvizhimost/kvartiry/arenda-dolgosrochnaya/komnaty_arenda");
        reader.MissingFields(capture).Should().BeEmpty();
    }

    [Theory]
    [InlineData("<div data-testid='ad-unavailable'>No longer available</div>")]
    [InlineData("<h1>Объявление неактивно</h1>")]
    [InlineData("<h2>E’lon mavjud emas</h2>")]
    public async Task Check_ShouldRecognizeExplicitUnavailableMarkers(string html)
    {
        LinkObservation? check = await new OlxCaptureReader().ReadAvailabilityAsync(Document(html), "Ab12");

        check.Should().NotBeNull();
        check!.SignalType.Should().Be(LinkSignalType.StrongNegative);
        check.Reason.Should().Be("soft_404");
    }

    [Theory]
    [InlineData("<title>Access denied</title>")]
    [InlineData("<title>Just a moment...</title><form id='challenge-form'></form>")]
    [InlineData("<h1>Unfamiliar page</h1>")]
    [InlineData("<div data-testid='listing-grid'><a href='/d/obyavlenie/other-IDQ7.html'>Related</a></div>")]
    public async Task Check_ShouldKeepUnknownAndChallengePagesInconclusive(string html)
    {
        (await new OlxCaptureReader().ReadAvailabilityAsync(Document(html), "Ab12")).Should().BeNull();
    }

    [Fact]
    public async Task Check_ShouldAcceptASameIdSlugRedirect_AndRejectAnUnrelatedLanding()
    {
        var reader = new OlxCaptureReader();
        FetchedDocument same = Document(Visible()) with { FinalUrl = new Uri("https://www.olx.uz/d/ru/obyavlenie/new-slug-IDAb12.html") };

        (await reader.ReadAvailabilityAsync(same, "Ab12"))!.SignalType.Should().Be(LinkSignalType.Present);
        (await reader.ReadAvailabilityAsync(same with { FinalUrl = new Uri("https://www.olx.uz/oz/") }, "Ab12")).Should().BeNull();
        FetchedDocument unrelatedMissing = Document("<div data-testid='ad-inactive'>Unavailable</div>") with
        {
            FinalUrl = new Uri("https://www.olx.uz/d/obyavlenie/other-IDQ7.html"), StatusCode = 404,
        };
        (await reader.ReadAvailabilityAsync(unrelatedMissing, "Ab12")).Should().BeNull();
        (await reader.ReadAvailabilityAsync(unrelatedMissing with { StatusCode = 200 }, "Ab12")).Should().BeNull();
        (await reader.ReadAvailabilityAsync(same, "Q7")).Should().BeNull();
    }

    [Fact]
    public async Task Check_ShouldRequireMatchingIdentityForInactiveHydration_AndLeaveConflictsUnresolved()
    {
        var reader = new OlxCaptureReader();
        string inactive = Native("2026-10-08T21:26:22+05:00", "2026-10-26T05:01:46+05:00", false);

        (await reader.ReadAvailabilityAsync(Document(inactive), "Ab12"))!.SignalType.Should().Be(LinkSignalType.StrongNegative);
        string conflict = Visible() + "<div data-testid='ad-unavailable'></div>" + Native("2026-10-08T21:26:22+05:00", "2026-10-26T05:01:46+05:00");
        (await reader.ReadAvailabilityAsync(Document(conflict), "Ab12")).Should().BeNull();
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task Check_ShouldReturnDirectMissingEvidence(int status)
    {
        LinkObservation? result = await new OlxCaptureReader().ReadAvailabilityAsync(Document("") with { StatusCode = status }, "Ab12");

        result!.Reason.Should().Be("direct_" + status);
        result.HttpStatus.Should().Be(status);
    }

    private static ChallengeProbe Probe(
        string html,
        string url = Ad,
        string contentType = "text/html")
    {
        return new()
        {
            RequestUri = new Uri(url),
            FinalUri = new Uri(url),
            StatusCode = 200,
            ContentType = contentType,
            Body = html,
        };
    }

    [Theory]
    [InlineData("<html><head><title>Access denied</title></head></html>", "challenge_title")]
    [InlineData("<title>Just a moment...</title><form id='challenge-form'></form>", "challenge_title")]
    [InlineData("<title>OLX.uz - Access Denied</title>", "challenge_title")]
    [InlineData("<title>Please solve the captcha</title><h1>One more step</h1>", "challenge_title")]
    [InlineData("<html><body><form action='/captcha/verify'></form></body></html>", "challenge_element")]
    [InlineData("<html><body><div id='cf-challenge-running'></div></body></html>", "challenge_element")]
    public void Detect_ShouldReportOlxChallengePagesAsChallenges(string html, string evidence)
    {
        ChallengeVerdict? verdict = new OlxCaptureReader().Detect(Probe(html));

        verdict!.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        verdict.Type.Should().Be(ChallengeType.CaptchaFriction);
        verdict.DetectorKey.Should().Be("olx_uz_website");
        verdict.Evidence.Should().Be(evidence);
    }

    [Fact]
    public void Detect_ShouldPassOrdinaryPagesOtherHostsAndNonHtml()
    {
        var reader = new OlxCaptureReader();

        reader.Detect(Probe(Visible() + Product())).Should().BeNull();
        reader.Detect(Probe("<title>Access denied</title>", "https://example.com/d/obyavlenie/desk-IDAb12.html")).Should().BeNull();
        reader.Detect(Probe("{\"title\":\"Access denied\"}", contentType: "application/json")).Should().BeNull();
    }

    [Theory]
    [InlineData("<div data-testid='offer_title'><h4>Ввод captcha на дому</h4></div>")]
    [InlineData("<div data-testid='listing-grid'><a href='/d/obyavlenie/other-IDQ7.html'>Ввод captcha на дому</a></div>")]
    [InlineData("<div data-testid='ad-inactive'>Объявление неактивно</div>")]
    public void Detect_ShouldPassAPageOfAds_WhenTheirWordsAreInItsTitle(string content)
    {
        new OlxCaptureReader().Detect(Probe("<title>Ввод captcha на дому - OLX.uz</title>" + content)).Should().BeNull();
    }

    [Fact]
    public void AddScfdWebBroker_ShouldPauseOnAnOlxChallengeThatTheGenericDetectorPasses()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection();
        services.AddScfdWebBroker<OlxSourceAdapter, OlxCaptureReader>(new ContentSourceKey(OlxConstants.SourceKey));
        using var provider = services.BuildServiceProvider();
        ChallengeProbe probe = Probe("<html><head><title>Access denied</title></head></html>");

        new GenericChallengeDetector(SystemUtcClock.Instance).Detect(probe).Should().BeNull();
        ChallengeVerdict? verdict = provider.GetRequiredService<IChallengeDetector>().Detect(probe);
        verdict!.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        verdict.DetectorKey.Should().Be("olx_uz_website");
    }

    [Theory]
    [InlineData("350 у.е.", "USD")]
    [InlineData("350 у. е.", "USD")]
    [InlineData("350 y.e.", "USD")]
    [InlineData("350 UE", "USD")]
    [InlineData("350 сум", "UZS")]
    [InlineData("350 USD", "USD")]
    public async Task Read_ShouldReadTheShownPriceCurrency_ConventionalUnitsIncluded(string shown, string currency)
    {
        string html = Visible().Replace("700 USD", shown, StringComparison.Ordinal);
        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();
        JsonElement offer = capture.Structured[0].GetProperty("offers");

        offer.GetProperty("price").GetString().Should().Be("350");
        offer.GetProperty("priceCurrency").GetString().Should().Be(currency);
    }

    [Theory]
    [InlineData("Ввод captcha на дому", false)]
    [InlineData("Access denied", true)]
    public async Task Read_ShouldSeeAChallengeTitle_OnlyWhenTheTitleStartsWithItsWords(string title, bool challenged)
    {
        var reader = new OlxCaptureReader();
        string html = Visible().Replace("<html lang='ru'>", $"<html lang='ru'><head><title>{title}</title></head>", StringComparison.Ordinal)
            .Replace("Oak desk", title, StringComparison.Ordinal);

        var read = await reader.ReadAsync(Document(html));

        (reader.Detect(Probe(html)) is not null).Should().Be(challenged);
        (read is Result<CaptureReadResult>.Failure).Should().Be(challenged);
    }

    [Theory]
    [InlineData("3 млн сум", null, null)]
    [InlineData("1,5 млн сум", null, null)]
    [InlineData("700 у.е./мес", "700", "USD")]
    [InlineData("500 000 сум.", "500000", "UZS")]
    [InlineData("350 сум/мес", "350", "UZS")]
    [InlineData("700", "700", null)]
    public async Task Read_ShouldReadAShownPrice_OnlyUpToAKnownUnitOrItsEnd(
        string shown,
        string? price,
        string? currency)
    {
        string html = Visible().Replace("700 USD", shown, StringComparison.Ordinal);

        Capture capture = (await new OlxCaptureReader().ReadAsync(Document(html))).ValueOrThrow().Captures.Single();
        JsonElement offer = capture.Structured[0].GetProperty("offers");

        (offer.TryGetProperty("price", out JsonElement amount) ? amount.GetString() : null).Should().Be(price);
        (offer.TryGetProperty("priceCurrency", out JsonElement unit) ? unit.GetString() : null).Should().Be(currency);
        capture.Warnings.Contains("price_not_extracted").Should().Be(price is null);
    }

    [Fact]
    public async Task Read_ShouldRespectCancellation()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Func<Task> read = () => new OlxCaptureReader().ReadAsync(Document(Visible()), cancelled.Token);

        await read.Should().ThrowAsync<OperationCanceledException>();
    }

    private static string Visible()
    {
        return "<html lang='ru'><div data-testid='offer_title'><h4>Oak desk</h4></div>"
            + "<div data-testid='ad_description'><h3>Description</h3><div><p>Full description.</p><p>Second paragraph. Телефон (+998) 71−205−1414.</p></div></div>"
            + "<div data-testid='ad-price-container'><h3>700 USD</h3></div><h4 data-testid='user-profile-user-name'>Public seller</h4>"
            + "<div data-testid='ad-parameters-container'><p>Condition: Used</p></div></html>";
    }

    private static string Product(string? validUntil = null)
    {
        return "<script type='application/ld+json'>" + JsonSerializer.Serialize(new
        {
            @type = "Product", name = "Structured title", description = "Structured fallback", url = Ad,
            offers = new { price = 700, priceCurrency = "USD", priceValidUntil = validUntil, areaServed = new { name = "Tashkent" } },
        }).Replace("\"type\"", "\"@type\"", StringComparison.Ordinal) + "</script>";
    }

    private static string Native(
        string createdTime,
        string lastRefreshTime,
        bool isActive = true)
    {
        string state = JsonSerializer.Serialize(new { ad = new { ad = new { id = 1234, url = Ad, createdTime, lastRefreshTime, validToTime = lastRefreshTime, isActive, status = isActive ? "active" : "inactive" } } });
        return "<script>window.__PRERENDERED_STATE__= " + JsonSerializer.Serialize(state) + ";</script>";
    }

    private static string NativeWithPropertyFacts(int floor, int viewCount)
    {
        var ad = new { id = 1234, url = Ad, @params = new[] { new { key = "floor", value = floor } }, price = new { viewCount } };
        string state = JsonSerializer.Serialize(new { ad = new { ad } });
        return "<script>window.__PRERENDERED_STATE__= " + JsonSerializer.Serialize(state) + ";</script>";
    }

    private static FetchedDocument Document(string html, string url = Ad)
    {
        return new() { RequestUrl = new Uri(url), FinalUrl = new Uri(url), StatusCode = 200, ContentType = "text/html", Body = Encoding.UTF8.GetBytes(html), FetchedAtUtc = DateTimeOffset.UtcNow };
    }
}
