using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

namespace ScfdAdapters.Tests.Unit.Sources.Caex;

public sealed class CaexCaptureReaderTests
{
    private static readonly Uri Calendar = new("https://caexuzbekistan.com/events-calendar/");

    [Theory]
    [InlineData("November 25–27, 2026", "2026-11-25", "2026-11-27")]
    [InlineData("5 December, 2026", "2026-12-05", null)]
    [InlineData("January 25-27, 2027", "2027-01-25", "2027-01-27")]
    [InlineData("November 25–27", null, null)]
    [InlineData("November 27–25, 2026", null, null)]
    [InlineData("November 30 – December 2, 2026", "2026-11-30", "2026-12-02")]
    [InlineData("December 30, 2026 – January 2, 2027", "2026-12-30", "2027-01-02")]
    [InlineData("December 30 – January 2, 2027", "2026-12-30", "2027-01-02")]
    [InlineData("November 30 – November 2, 2026", null, null)]
    [InlineData("November 30 – December 2", null, null)]
    public async Task ReadAsync_ShouldReadOnlyTheDatesStatedInTheCalendarRow(
        string date,
        string? starts,
        string? ends)
    {
        var read = await new CaexCaptureReader().ReadAsync(Document(Row(date)));
        var result = read.Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        var capture = result.Captures.Should().ContainSingle().Subject;
        result.IsComplete.Should().BeFalse();
        capture.ExternalKey.Should().Be("https://caexuzbekistan.com/2026/09/02/titf-2026/");
        capture.PublishedAtUtc.Should().BeNull();
        var item = capture.Structured.Single();
        (item.TryGetProperty("startDate", out var start) ? start.GetString() : null).Should().Be(starts);
        (item.TryGetProperty("endDate", out var end) ? end.GetString() : null).Should().Be(ends);
        item.GetProperty("caex").GetProperty("dateRaw").GetString().Should().Be(date);
        item.TryGetProperty("offers", out _).Should().BeFalse();
        capture.Links.Should().Contain(link => link.Url == "https://titf.uz/");
    }

    [Fact]
    public async Task ReadAsync_ShouldKeepEventIdentity_WhenRowsAreRescheduledAndRepeated()
    {
        var reader = new CaexCaptureReader();
        var old = (await reader.ReadAsync(Document(Row("November 25–27, 2026"))))
            .Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();
        var updated = (await reader.ReadAsync(Document(Row("November 26–28, 2026") + Row("November 26–28, 2026"))))
            .Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Single();

        updated.ExternalKey.Should().Be(old.ExternalKey);
        updated.ContentProjection.Should().NotBe(old.ContentProjection);
    }

    [Fact]
    public async Task ReadAsync_ShouldFail_WhenLinksAreOffsiteOrPageIsUnrecognized()
    {
        var reader = new CaexCaptureReader();
        reader.IsAllowed(Calendar).Should().BeTrue();
        reader.IsAllowed(new("https://titf.uz/")).Should().BeFalse();
        reader.IsAllowed(new("https://caexuzbekistan.com/wp-json/")).Should().BeFalse();
        reader.IsAllowed(new("https://caexuzbekistan.com:444/events-calendar/")).Should().BeFalse();
        string html = Row("November 25–27, 2026").Replace("href='/2026/09/02/titf-2026/'", "href='https://titf.uz/2026/09/02/other/'");
        (await reader.ReadAsync(Document(html))).Should().BeOfType<Result<CaptureReadResult>.Failure>();
        (await reader.ReadAsync(Document("<html><title>Verify your browser</title></html>")))
            .Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldReturnNoRowsForAnEmptyCalendarAndFail_WhenPostsAreUnrecognized()
    {
        var reader = new CaexCaptureReader();
        string empty = "<div class='wp-block-query caex-date-filterable'><p class='wp-block-query-no-results'>No events</p></div>";
        string drifted = "<div class='wp-block-query caex-date-filterable'><ul class='caex-events-list wp-block-post-template'>"
            + "<li class='wp-block-post'><div class='caex-event-card'><h3><a href='/2026/09/02/titf-2026/'>TITF 2026</a></h3></div></li></ul></div>";

        var read = (await reader.ReadAsync(Document(empty))).Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value;
        read.Captures.Should().BeEmpty();
        read.IsComplete.Should().BeFalse();
        (await reader.ReadAsync(Document(drifted))).Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    [Fact]
    public async Task ReadAsync_ShouldWarnOfSkippedRows_WhenUnreadableRowsSitBesideReadableOnes()
    {
        string untitled = Row("May 20–22, 2027").Replace("TITF 2026", string.Empty, StringComparison.Ordinal);

        var capture = (await new CaexCaptureReader().ReadAsync(Document(Row("November 25–27, 2026") + untitled)))
            .Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Captures.Should().ContainSingle().Subject;

        capture.Warnings.Should().Equal("rows_skipped");
        (await new CaexCaptureReader().ReadAsync(Document(untitled))).Should().BeOfType<Result<CaptureReadResult>.Failure>();
    }

    private static FetchedDocument Document(string html)
    {
        return new()
        {
            RequestUrl = Calendar,
            FinalUrl = Calendar,
            Body = Encoding.UTF8.GetBytes(html),
            FetchedAtUtc = new DateTimeOffset(2026, 11, 9, 8, 0, 0, TimeSpan.Zero),
            StatusCode = 200,
            ContentType = "text/html",
        };
    }

    private static string Row(string date)
    {
        return
            $"""
            <article class="caex-event-row">
              <h3 class="wp-block-post-title"><a href='/2026/09/02/titf-2026/'>TITF 2026</a></h3>
              <p class="caex-event-row-date">{date}</p>
              <p class="caex-event-row-organizer">Iteca Exhibitions</p>
              <p class="wp-block-post-excerpt__excerpt">The Silk Road tourism exhibition.</p>
              <div class="caex-event-row-website"><a href='https://titf.uz/'>Website</a></div>
            </article>
            """;
    }
}
