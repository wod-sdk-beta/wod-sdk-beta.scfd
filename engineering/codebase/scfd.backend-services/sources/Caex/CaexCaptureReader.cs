using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Reads CAEx venue calendar rows without treating detail URL dates or access links as event facts.</summary>
public sealed partial class CaexCaptureReader : ICaptureReader, IFetchDestinationPolicy
{
    private const string RowsSkippedWarning = "rows_skipped";

    // The WordPress query block of the dated calendar (live, 2026-11-30); its post list is not rendered when it is empty.
    private const string CalendarBlock = ".caex-date-filterable";

    /// <inheritdoc />
    public string Key => CaexSourceAdapter.AdapterKey;

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return IsSameOrigin(destination)
            && destination.AbsolutePath.TrimEnd('/') == CaexSourceAdapter.CalendarPath
            && destination.Query.Length == 0 && destination.Fragment.Length == 0;
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return IsAllowed(document.FinalUrl)
            && (document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) ?? true);
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        if (!CanRead(document))
            return Refused(CaexTexts.NotCalendar);

        IDocument html = await new HtmlParser().ParseDocumentAsync(Encoding.UTF8.GetString(document.Body.Span), cancellationToken);
        IHtmlCollection<IElement> rows = html.QuerySelectorAll(".caex-event-row");

        // Between seasons the query block lists no posts; only a page without it, or without rows, is markup drift.
        if (rows.Length == 0)
            return html.QuerySelector(CalendarBlock) is { } calendar && calendar.QuerySelector(".wp-block-post") is null
                ? Result<CaptureReadResult>.Ok(new() { IsComplete = false })
                : Refused(CaexTexts.CalendarEmpty);

        var captures = new List<Capture>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int skipped = 0;
        foreach (IElement row in rows)
        {
            IElement? heading = row.QuerySelector(".wp-block-post-title a[href]");
            string title = Text(heading);

            if (title.Length == 0 || ResolveLink(document.FinalUrl, heading?.GetAttribute("href")) is not { } detail
                || !IsSameOrigin(detail) || !DetailPath().IsMatch(detail.AbsolutePath))
            {
                skipped++;
                continue;
            }

            string canonical = new UriBuilder(detail) { Query = string.Empty, Fragment = string.Empty }.Uri.AbsoluteUri;

            if (!seen.Add(canonical))
                continue;

            string rawDate = Text(row.QuerySelector(".caex-event-row-date"));
            var dates = ReadDates(rawDate);
            string organizer = Text(row.QuerySelector(".caex-event-row-organizer"));
            string description = Text(row.QuerySelector(".wp-block-post-excerpt__excerpt"));
            string calendar = document.FinalUrl.AbsoluteUri;
            var node = new Dictionary<string, object?>
            {
                ["@context"] = "https://schema.org",
                ["@type"] = "Event",
                ["@id"] = canonical,
                ["url"] = canonical,
                ["name"] = title,
                ["description"] = description.Length > 0 ? description : title,
                ["inLanguage"] = "en",
                ["location"] = new { name = "CAEx Uzbekistan", address = new { addressLocality = "Tashkent", addressCountry = "UZ" } },
                ["caex"] = new { recordKind = "event", evidenceRole = "venue-calendar", calendarUrl = calendar, dateRaw = rawDate },
            };
            if (organizer.Length > 0)
                node["organizer"] = new { name = organizer };
            if (dates.Start is { } start)
                node["startDate"] = start.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            if (dates.End is { } end)
                node["endDate"] = end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            List<CaptureLink> links = [new() { Url = calendar, Text = "Venue calendar" }];
            string? website = row.QuerySelector(".caex-event-row-website a[href]")?.GetAttribute("href");
            if (Uri.TryCreate(website, UriKind.Absolute, out Uri? organizerSite) && IsPublicWebLink(organizerSite))
                links.Add(new() { Url = organizerSite.AbsoluteUri, Text = "Event website" });

            JsonElement structured = JsonSerializer.SerializeToElement(node);
            captures.Add(new()
            {
                ExternalKey = canonical,
                OriginKey = canonical,
                Url = canonical,
                RequestUrl = document.RequestUrl.AbsoluteUri,
                FinalUrl = document.FinalUrl.AbsoluteUri,
                CapturedAtUtc = document.FetchedAtUtc,
                HttpStatus = document.StatusCode,
                ContentType = document.ContentType,
                Body = document.Body,
                Locale = "en",
                ContentProjection = JsonSerializer.Serialize(new { structured, links }),
                Structured = [structured],
                Links = links,
                Warnings = dates.Start is null ? ["calendar_date_unknown"] : [],
            });
        }

        if (captures.Count == 0)
            return Refused(CaexTexts.RowsUnreadable);

        return Result<CaptureReadResult>.Ok(new()
        {
            Captures = skipped == 0 ? captures
                : [.. captures.Select(capture => capture with { Warnings = [.. capture.Warnings, RowsSkippedWarning] })],
            IsComplete = false,
        });
    }

    private static (DateOnly? Start, DateOnly? End) ReadDates(string label)
    {
        Match date = MonthFirst().Match(label);

        if (date.Success && TryDate(date, "month", "start", "year", out var start))
        {
            if (!date.Groups["end"].Success)
                return (start, null);

            return TryDate(date, "month", "end", "year", out var end) && end >= start ? (start, end) : (null, null);
        }

        date = CrossMonth().Match(label);

        if (date.Success && TryDate(date, "endMonth", "end", "year", out var last)
            && TryDate(date, "month", "start", date.Groups["startYear"].Success ? "startYear" : "year", out var first))
        {
            // With one printed year, a range that runs from December into January starts in the year before.
            if (first > last && !date.Groups["startYear"].Success && first.Month > last.Month)
                first = first.AddYears(-1);

            return first <= last ? (first, last) : (null, null);
        }

        date = DayFirst().Match(label);
        return date.Success && TryDate(date, "month", "start", "year", out start) ? (start, null) : (null, null);
    }

    private static bool TryDate(
        Match match,
        string month,
        string day,
        string year,
        out DateOnly date)
    {
        return DateOnly.TryParseExact(
            $"{match.Groups[month].Value} {match.Groups[day].Value} {match.Groups[year].Value}",
                ["MMMM d yyyy", "MMM d yyyy"], CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
            && date.Year is >= 2000 and <= 2100;
    }

    private static Uri? ResolveLink(Uri page, string? link)
    {
        return !string.IsNullOrWhiteSpace(link) && Uri.TryCreate(page, link, out Uri? url) && IsPublicWebLink(url) ? url : null;
    }

    private static bool IsSameOrigin(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme == Uri.UriSchemeHttps
            && url.IdnHost == CaexSourceAdapter.Host && url.IsDefaultPort && url.UserInfo.Length == 0;
    }

    private static bool IsPublicWebLink(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme is "http" or "https" && url.UserInfo.Length == 0;
    }

    private static string Text(IElement? element)
    {
        return Spaces().Replace(element?.TextContent.Trim() ?? "", " ");
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.Validation));
    }

    [GeneratedRegex(@"^/[0-9]{4}/[0-9]{2}/[0-9]{2}/[^/]+/?$", RegexOptions.CultureInvariant)]
    private static partial Regex DetailPath();

    [GeneratedRegex(@"^(?<month>[a-zA-Z]+)\s+(?<start>[0-9]{1,2})(?:\s*[-–—]\s*(?<end>[0-9]{1,2}))?,\s*(?<year>[0-9]{4})$", RegexOptions.CultureInvariant)]
    private static partial Regex MonthFirst();

    [GeneratedRegex(@"^(?<month>[a-zA-Z]+)\s+(?<start>[0-9]{1,2})(?:,\s*(?<startYear>[0-9]{4}))?\s*[-–—]\s*(?<endMonth>[a-zA-Z]+)\s+(?<end>[0-9]{1,2}),\s*(?<year>[0-9]{4})$",
        RegexOptions.CultureInvariant)]
    private static partial Regex CrossMonth();

    [GeneratedRegex(@"^(?<start>[0-9]{1,2})\s+(?<month>[a-zA-Z]+),\s*(?<year>[0-9]{4})$", RegexOptions.CultureInvariant)]
    private static partial Regex DayFirst();

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
