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

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Reads published event dates and artisan application evidence separately.</summary>
public sealed partial class CraftfairCaptureReader : ICaptureReader, IFetchDestinationPolicy, ILinkAvailabilityReader
{
    // Unverified: the site answers automated reads with a challenge, so its empty-list markup is not yet observed.
    private const string EmptyListing = ".events-empty, .empty-state, .no-results, .no-events";

    /// <inheritdoc />
    public string Key => "craftfair-uz";

    /// <inheritdoc />
    public bool IsAllowed(Uri destination)
    {
        return destination.IsAbsoluteUri && destination.Scheme is "http" or "https"
            && destination.IsDefaultPort && destination.UserInfo.Length == 0
            && destination.IdnHost is "craftfair.uz" or "www.craftfair.uz"
            && EventPath().IsMatch(destination.AbsolutePath);
    }

    /// <inheritdoc />
    public bool CanRead(FetchedDocument document)
    {
        return IsAllowed(document.FinalUrl)
            && (document.ContentType?.Contains("html", StringComparison.OrdinalIgnoreCase) ?? true);
    }

    /// <inheritdoc />
    public bool CanCheck(FetchedDocument document)
    {
        return IsAllowed(document.RequestUrl) && !IsListing(document.RequestUrl);
    }

    /// <inheritdoc />
    public async Task<LinkObservation?> ReadAvailabilityAsync(
        FetchedDocument document,
        string externalKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        // Only the requested call's own page answers for it; a redirect elsewhere proves nothing.
        if (!CanCheck(document) || !IsAllowed(document.FinalUrl) || Page(document.FinalUrl) != Page(document.RequestUrl))
            return null;
        if (document.StatusCode is 404 or 410)
            return new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_" + document.StatusCode, HttpStatus = document.StatusCode };
        if (document.StatusCode != 200)
            return null;

        // The read requires the call's title and event panel, so a stand-in page at the same address stays inconclusive.
        Result<CaptureReadResult> read = await ReadAsync(document, cancellationToken);

        return read is Result<CaptureReadResult>.Success { Value.Captures: [_] }
            ? new() { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 } : null;
    }

    /// <summary>Names a call's page apart from its query, scheme and <c>www.</c> host alias.</summary>
    private static string Page(Uri url)
    {
        return (url.IdnHost.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? url.IdnHost[4..] : url.IdnHost).ToLowerInvariant()
            + url.AbsolutePath.TrimEnd('/');
    }

    /// <inheritdoc />
    public async Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!CanRead(document))
            return Refused(CraftfairTexts.NotPublicHtml);

        IDocument html = await new HtmlParser().ParseDocumentAsync(Encoding.UTF8.GetString(document.Body.Span), cancellationToken);

        if (IsListing(document.FinalUrl))
        {
            // A list with no cards is empty only when it says so; otherwise the cards' markup has drifted.
            if (html.QuerySelector(".event-card-title a[href]") is null && html.QuerySelector(EmptyListing) is null)
                return Refused(CraftfairTexts.ListWithoutCards);

            var discovered = html.QuerySelectorAll(".event-card-title a[href], a[rel='next'][href]")
                .Select(element => Resolve(document.FinalUrl, element.GetAttribute("href")))
                .Where(uri => uri is not null && uri.IdnHost == document.FinalUrl.IdnHost && EventPath().IsMatch(uri.AbsolutePath))
                .Select(uri => new DiscoveredUrl { Url = uri!.AbsoluteUri, IsListing = uri.AbsolutePath.TrimEnd('/') == "/events" })
                .DistinctBy(item => item.Url).ToArray();
            return Result<CaptureReadResult>.Ok(new() { Discovered = discovered, IsComplete = false });
        }

        string title = Clean(html.QuerySelector("h1.h1, h1")?.TextContent);

        if (title.Length == 0 || html.QuerySelector(".event-detail-panel") is null)
            return Refused(CraftfairTexts.DetailIncomplete);

        var fields = html.QuerySelectorAll(".sidebar-meta-item")
            .Select(item => new { Label = Clean(item.QuerySelector(".meta-label")?.TextContent), Value = Clean(item.QuerySelector(".meta-val")?.TextContent) })
            .Where(item => item.Label.Length > 0)
            .GroupBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First().Value, StringComparer.OrdinalIgnoreCase);
        fields.TryGetValue("Event dates", out string? dateText);
        fields.TryGetValue("Registration deadline", out string? deadlineText);
        fields.TryGetValue("Location", out string? location);
        var dates = Dates(dateText);
        string statusText = Clean(html.QuerySelector(".status-badge")?.TextContent);
        bool closed = statusText.Contains("closed", StringComparison.OrdinalIgnoreCase);
        string? deadline = html.QuerySelector(".countdown-minimal[data-deadline]")?.GetAttribute("data-deadline");
        if (deadline is null || !DateTimeOffset.TryParseExact(deadline, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            deadline = Day(deadlineText);
        string text = Clean(html.QuerySelector(".event-detail-panel .detail-rich-text")?.TextContent);
        string canonical = Canonical(document.FinalUrl);
        string locale = html.DocumentElement?.GetAttribute("lang") ?? "en";
        var evidence = new
        {
            reader = "craftfair", recordKind = "event", fields, eventDatesRaw = dateText,
            applicationDeadline = deadline, applicationDeadlineRaw = deadlineText, applicationStatusRaw = statusText,
            participation = new { artisan = closed ? "closed" : "unknown", visitor = "unknown", vendor = "unknown", exhibitor = "unknown", runway = "unknown" },
            eligibility = "unknown", fees = "unknown",
        };
        var node = new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org", ["@type"] = "Event", ["@id"] = canonical,
            ["name"] = title, ["description"] = text, ["url"] = canonical, ["inLanguage"] = locale,
            ["craftfair"] = evidence,
        };
        if (dates.Start is not null) node["startDate"] = dates.Start;
        if (dates.End is not null) node["endDate"] = dates.End;
        if (!string.IsNullOrWhiteSpace(location)) node["location"] = new { name = location };
        var links = html.QuerySelectorAll(".event-detail-panel a[href], .event-side-panel a[href]")
            .Where(anchor => anchor.GetAttribute("href") is { } href && !href.TrimStart().StartsWith('#'))
            .Select(anchor => new { Url = Resolve(document.FinalUrl, anchor.GetAttribute("href")), Text = Clean(anchor.TextContent) })
            .Where(link => link.Url is not null)
            .Select(link => new CaptureLink { Url = link.Url!.AbsoluteUri, Text = link.Text })
            .DistinctBy(link => link.Url).ToArray();
        string? image = Resolve(document.FinalUrl, html.QuerySelector(".event-banner img[src]")?.GetAttribute("src"))?.AbsoluteUri;
        CaptureMedia[] media = image is null ? [] : [new() { Url = image, Type = MediaType.Image, Position = 0 }];
        JsonElement structured = JsonSerializer.SerializeToElement(node);
        var capture = new Capture
        {
            ExternalKey = canonical, Url = canonical, OriginKey = canonical, Locale = locale,
            RequestUrl = document.RequestUrl.AbsoluteUri, FinalUrl = document.FinalUrl.AbsoluteUri,
            CapturedAtUtc = document.FetchedAtUtc, HttpStatus = document.StatusCode, ContentType = document.ContentType, Body = document.Body,
            ContentProjection = JsonSerializer.Serialize(new { canonical, structured, links, media }),
            Structured = [structured], Links = links, Media = media,
            Warnings = dates.Start is null ? ["event_date_unknown"] : [],
        };
        return Result<CaptureReadResult>.Ok(new() { Captures = [capture], IsComplete = false });
    }

    private static (string? Start, string? End) Dates(string? raw)
    {
        Match match = SameMonthRange().Match(raw ?? string.Empty);

        if (match.Success)
        {
            string? start = Day(match.Groups[1].Value + " " + match.Groups[3].Value + ", " + match.Groups[4].Value);
            string? end = Day(match.Groups[2].Value + " " + match.Groups[3].Value + ", " + match.Groups[4].Value);
            return start is not null && end is not null && string.CompareOrdinal(start, end) <= 0 ? (start, end) : (null, null);
        }

        match = CrossMonthRange().Match(raw ?? string.Empty);

        if (match.Success)
        {
            string year = match.Groups["year"].Value;
            bool startYear = match.Groups["startYear"].Success;

            if (Date(match.Groups["endDay"].Value + " " + match.Groups["endMonth"].Value + ", " + year) is not { } last
                || Date(match.Groups["startDay"].Value + " " + match.Groups["startMonth"].Value + ", "
                    + (startYear ? match.Groups["startYear"].Value : year)) is not { } first)
                return (null, null);

            // With one printed year, a range that runs from December into January starts in the year before.
            if (first > last && !startYear && first.Month > last.Month)
                first = first.AddYears(-1);

            return first <= last ? (Format(first), Format(last)) : (null, null);
        }

        string? day = Day(raw);
        return (day, day);
    }

    private static string? Day(string? raw)
    {
        return Date(raw) is { } day ? Format(day) : null;
    }

    private static DateOnly? Date(string? raw)
    {
        return DateOnly.TryParseExact(raw, ["d MMMM, yyyy", "dd MMMM, yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day)
            ? day : null;
    }

    private static string Format(DateOnly day)
    {
        return day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static bool IsListing(Uri url)
    {
        return url.AbsolutePath.TrimEnd('/') == "/events";
    }

    private static string Canonical(Uri url)
    {
        return new UriBuilder(url) { Query = string.Empty, Fragment = string.Empty }.Uri.AbsoluteUri;
    }

    private static Uri? Resolve(Uri basis, string? raw)
    {
        return !string.IsNullOrWhiteSpace(raw) && Uri.TryCreate(basis, raw, out Uri? uri) && uri.Scheme is "https" or "http" && uri.UserInfo.Length == 0
            ? new UriBuilder(uri) { Fragment = string.Empty }.Uri : null;
    }

    private static Result<CaptureReadResult> Refused(ErrorText text)
    {
        return Result<CaptureReadResult>.Fail(text.ToError(AppErrorType.SerializationFailed));
    }

    private static string Clean(string? text)
    {
        return Space().Replace(text ?? string.Empty, " ").Trim().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"^\s*(\d{1,2})\s*[-–—]\s*(\d{1,2})\s+([A-Za-z]+),?\s+(20\d{2})\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex SameMonthRange();
    [GeneratedRegex(@"^\s*(?<startDay>\d{1,2})\s+(?<startMonth>[A-Za-z]+)(?:,?\s+(?<startYear>20\d{2}))?\s*[-–—]\s*(?<endDay>\d{1,2})\s+(?<endMonth>[A-Za-z]+),?\s+(?<year>20\d{2})\s*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex CrossMonthRange();
    [GeneratedRegex(@"^/events(?:/[^/]+)?/?$", RegexOptions.CultureInvariant)]
    private static partial Regex EventPath();
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Space();
}
