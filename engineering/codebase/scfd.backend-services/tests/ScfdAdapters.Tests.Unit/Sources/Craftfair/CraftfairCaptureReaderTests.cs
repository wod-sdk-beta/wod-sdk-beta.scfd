using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

namespace ScfdAdapters.Tests.Unit.Sources.Craftfair;

/// <summary>Reduced Craftfair markup separates event dates from application status and countdowns.</summary>
public sealed class CraftfairCaptureReaderTests
{
    private const string Article = "https://craftfair.uz/events/craft-fair-2026?lang=en";

    [Fact]
    public async Task Read_ShouldUseTheEventSpan_AndPreserveTheSeparateClosedApplicationDeadline()
    {
        Capture capture = (await Read(Page())).Captures.Single();
        JsonElement node = capture.Structured.Single();
        JsonElement evidence = node.GetProperty("craftfair");

        node.GetProperty("startDate").GetString().Should().Be("2026-11-25");
        node.GetProperty("endDate").GetString().Should().Be("2026-11-27");
        evidence.GetProperty("applicationDeadline").GetString().Should().Be("2026-10-26T23:59:59+05:00");
        evidence.GetProperty("applicationStatusRaw").GetString().Should().Be("Applications are closed");
        evidence.GetProperty("participation").GetProperty("artisan").GetString().Should().Be("closed");
        evidence.GetProperty("participation").GetProperty("visitor").GetString().Should().Be("unknown");
        evidence.GetProperty("fees").GetString().Should().Be("unknown");
        capture.PublishedAtUtc.Should().BeNull();
        capture.ExternalKey.Should().Be("https://craftfair.uz/events/craft-fair-2026");
    }

    [Fact]
    public async Task Read_ShouldOmitPlaceholderProgrammeLinks_AndPreserveObservedExternalRegistrationLinks()
    {
        Capture capture = (await Read(Page())).Captures.Single();

        capture.Links.Should().ContainSingle();
        capture.Links.Single().Url.Should().Be("https://organizer.example/application?fair=2026");
        capture.Links.Should().NotContain(link => link.Text == "Programme");
    }

    [Theory]
    [InlineData("25 - 27 November")]
    [InlineData("25 November")]
    public async Task Read_ShouldNeverSupplyTheCountdownYearForYearlessEventDates(string rawDates)
    {
        Capture capture = (await Read(Page(rawDates))).Captures.Single();
        JsonElement node = capture.Structured.Single();

        node.TryGetProperty("startDate", out _).Should().BeFalse();
        node.TryGetProperty("endDate", out _).Should().BeFalse();
        node.GetProperty("craftfair").GetProperty("applicationDeadline").GetString().Should().Be("2026-10-26T23:59:59+05:00");
        capture.Warnings.Should().Contain("event_date_unknown");
    }

    [Theory]
    [InlineData("28 February - 2 March, 2026", "2026-02-28", "2026-03-02")]
    [InlineData("30 December, 2026 - 2 January, 2027", "2026-12-30", "2027-01-02")]
    [InlineData("30 December - 2 January, 2027", "2026-12-30", "2027-01-02")]
    [InlineData("30 November - 2 November, 2026", null, null)]
    [InlineData("28 February - 2 March", null, null)]
    public async Task Read_ShouldKeepEventDatesThatCrossAMonthOrYearEnd(
        string rawDates,
        string? start,
        string? end)
    {
        Capture capture = (await Read(Page(rawDates))).Captures.Single();
        JsonElement node = capture.Structured.Single();

        (node.TryGetProperty("startDate", out JsonElement first) ? first.GetString() : null).Should().Be(start);
        (node.TryGetProperty("endDate", out JsonElement last) ? last.GetString() : null).Should().Be(end);
        node.GetProperty("craftfair").GetProperty("eventDatesRaw").GetString().Should().Be(rawDates);
    }

    [Fact]
    public async Task Read_ShouldFailAListWithoutCards_UnlessItShowsAnExplicitEmptyState()
    {
        const string Listing = "https://craftfair.uz/events?lang=en";
        string drifted = "<html><body><article class=\"event-tile\"><a href=\"/events/craft-fair-2026\">Craft fair</a></article></body></html>";
        string empty = "<html><body><div class=\"empty-state\">No events yet</div></body></html>";

        (await new CraftfairCaptureReader().ReadAsync(Document(drifted, Listing))).Should().BeOfType<Result<CaptureReadResult>.Failure>();
        CaptureReadResult result = await Read(empty, Listing);
        result.Discovered.Should().BeEmpty();
        result.Captures.Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://craftfair.uz/events?lang=en", true)]
    [InlineData("https://www.craftfair.uz/events/craft-fair-2026", true)]
    [InlineData("https://craftfair.uz/", false)]
    [InlineData("https://craftfair.uz/news/maintenance", false)]
    [InlineData("https://craftfair.uz:8443/events", false)]
    [InlineData("https://craftfair.uz.attacker.example/events", false)]
    public void Allows_ShouldKeepFetchesAndRedirectsOnTheEventRoutes(string url, bool expected)
    {
        new CraftfairCaptureReader().IsAllowed(new Uri(url)).Should().Be(expected);
    }

    [Fact]
    public async Task Check_ShouldConfirmOnlyTheCallsOwnPage_AndKeepRedirectsAndStandInsInconclusive()
    {
        const string Key = "https://craftfair.uz/events/craft-fair-2026";
        var reader = new CraftfairCaptureReader();
        FetchedDocument own = Document(Page(), Key);

        (await reader.ReadAvailabilityAsync(own, Key))!.SignalType.Should().Be(LinkSignalType.Present);
        (await reader.ReadAvailabilityAsync(own with { FinalUrl = new Uri("https://craftfair.uz/events?lang=en") }, Key)).Should().BeNull();
        (await reader.ReadAvailabilityAsync(own with { FinalUrl = new Uri("https://craftfair.uz/events/other-fair") }, Key)).Should().BeNull();
        (await reader.ReadAvailabilityAsync(Document("<html><body><h1>Page not found</h1></body></html>", Key), Key)).Should().BeNull();
        reader.CanCheck(Document(Page(), "https://craftfair.uz/events")).Should().BeFalse();
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task Check_ShouldReturnDirectMissingEvidence_OnlyWithoutARedirect(int status)
    {
        const string Key = "https://craftfair.uz/events/craft-fair-2026";
        var reader = new CraftfairCaptureReader();
        FetchedDocument missing = Document(string.Empty, Key) with { StatusCode = status };

        LinkObservation? direct = await reader.ReadAvailabilityAsync(missing, Key);

        direct!.SignalType.Should().Be(LinkSignalType.StrongNegative);
        direct.Reason.Should().Be("direct_" + status);
        (await reader.ReadAvailabilityAsync(missing with { FinalUrl = new Uri("https://craftfair.uz/events/other") }, Key)).Should().BeNull();
    }

    [Theory]
    [InlineData(Article)]
    [InlineData("url:4f2b8c1d9e7a6b5c4d3e2f1a0b9c8d7e6f5a4b3c2d1e0f9a8b7c6d5e4f3a2b1c")]
    public async Task Check_ShouldKeepADirectMissingDetailGone_WhateverKeyTheItemCarries(string key)
    {
        // A detail 404 reaches the reader with the item's key: the target itself, or url:<sha> for a FollowUp item.
        var reader = new CraftfairCaptureReader();
        FetchedDocument missing = Document(string.Empty, Article) with { StatusCode = 404 };

        reader.CanCheck(missing).Should().BeTrue();
        LinkObservation? gone = await reader.ReadAvailabilityAsync(missing, key);

        gone!.SignalType.Should().Be(LinkSignalType.StrongNegative);
        gone.ExternalKey.Should().Be(key);
        gone.Reason.Should().Be("direct_404");
        (await reader.ReadAvailabilityAsync(Document(Page(), Article), key))!.SignalType.Should().Be(LinkSignalType.Present);
    }

    [Fact]
    public async Task Read_ShouldFallBackToThePrintedDeadlineDay_WhenTheCountdownHasNoTimeZone()
    {
        string html = Page().Replace("2026-10-26T23:59:59+05:00", "2026-10-26T23:59:59", StringComparison.Ordinal);

        JsonElement node = (await Read(html)).Captures.Single().Structured.Single();

        node.GetProperty("craftfair").GetProperty("applicationDeadline").GetString().Should().Be("2026-10-26");
        node.GetProperty("startDate").GetString().Should().Be("2026-11-25");
    }

    [Fact]
    public async Task Read_ShouldDiscoverOnlyObservedEventCardsAndNextListingLinks()
    {
        string html =
            """
            <html><body>
            <h3 class="event-card-title"><a href="/events/craft-fair-2026?lang=en">Craft fair</a></h3>
            <h3 class="event-card-title"><a href="/events/craft-fair-2026?lang=en">Duplicate</a></h3>
            <h3 class="event-card-title"><a href="/events-preview">Unrelated route</a></h3>
            <h3 class="event-card-title"><a href="https://craftfair.uz.attacker.example/events/other">Other host</a></h3>
            <a rel="next" href="/events?lang=en&amp;page=2">Next</a>
            <a href="/events/undisplayed-card">Navigation only</a>
            <button>More</button>
            </body></html>
            """;

        CaptureReadResult result = await Read(html, "https://craftfair.uz/events?lang=en");

        result.IsComplete.Should().BeFalse();
        result.Captures.Should().BeEmpty();
        result.Discovered.Should().HaveCount(2);
        result.Discovered.Should().Contain(item => item.Url == Article && !item.IsListing);
        result.Discovered.Should().Contain(item => item.Url == "https://craftfair.uz/events?lang=en&page=2" && item.IsListing);
    }

    [Theory]
    [InlineData("https://craftfair.uz/events", "text/html", true)]
    [InlineData("https://craftfair.uz/events-preview", "text/html", false)]
    [InlineData("https://craftfair.uz.attacker.example/events", "text/html", false)]
    [InlineData("https://craftfair.uz/events", "application/xml", false)]
    public void CanRead_ShouldBindOnlyPublicEventHtml(
        string url,
        string contentType,
        bool expected)
    {
        new CraftfairCaptureReader().CanRead(Document("<html />", url, contentType)).Should().Be(expected);
    }

    private static async Task<CaptureReadResult> Read(string html, string url = Article)
    {
        Result<CaptureReadResult> result = await new CraftfairCaptureReader().ReadAsync(Document(html, url));

        return result is Result<CaptureReadResult>.Success success ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<CaptureReadResult>.Failure)result).Error.Message);
    }

    private static FetchedDocument Document(
        string html,
        string url,
        string contentType = "text/html")
    {
        return new()
        {
            RequestUrl = new Uri(url), FinalUrl = new Uri(url), StatusCode = 200, ContentType = contentType,
            Body = Encoding.UTF8.GetBytes(html),
            FetchedAtUtc = new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero),
        };
    }

    private static string Page(string eventDates = "25 - 27 November, 2026")
    {
        return
            $"""
            <html lang="en"><body><h1 class="h1">Craft Fair 2026</h1>
            <article class="event-detail-panel"><div class="detail-rich-text"><p>Garments and artisan crafts.</p></div>
            <a class="btn-editorial-outline" href="#">Programme</a></article>
            <aside class="event-side-panel"><span class="status-badge">Applications are closed</span>
            <div class="countdown-minimal" data-deadline="2026-10-26T23:59:59+05:00"></div>
            <div class="sidebar-meta-item"><span class="meta-label">Event dates</span><span class="meta-val">{eventDates}</span></div>
            <div class="sidebar-meta-item"><span class="meta-label">Registration deadline</span><span class="meta-val highlight">26 October, 2026</span></div>
            <div class="sidebar-meta-item"><span class="meta-label">Location</span><span class="meta-val">Example expo centre</span></div>
            <a href="https://organizer.example/application?fair=2026">Registration information</a></aside>
            </body></html>
            """;
    }
}
