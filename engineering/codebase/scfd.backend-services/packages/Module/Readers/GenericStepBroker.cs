using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Fetches one direct web step, selects a parser and reports refusal or link evidence unchanged. A check that lands
/// on another page proves nothing about the link, a detail page the source marks removed retires it, and a parse failure
/// carries the reader's own reason.</summary>
public sealed class GenericStepBroker : IStepBroker
{
    private const string NoReader = "No reader recognized this response.";
    private const int ReasonLimit = 300;

    private readonly IPageFetcher fetcher;
    private readonly IReadOnlyList<ICaptureReader> readers;

    /// <summary>Creates a broker for one adapter step.</summary>
    /// <param name="adapterKey">The generic family adapter's key.</param>
    /// <param name="stepKey">The enumerate, detail or check step.</param>
    /// <param name="fetcher">The direct, paced and policy-aware fetcher.</param>
    /// <param name="readers">The generic parsers, in precedence order.</param>
    public GenericStepBroker(string adapterKey, string stepKey, IPageFetcher fetcher, IEnumerable<ICaptureReader> readers)
    {
        AdapterKey = adapterKey;
        StepKey = stepKey;
        this.fetcher = fetcher;
        this.readers = readers.ToList();
    }

    /// <inheritdoc />
    public string AdapterKey { get; }

    /// <inheritdoc />
    public string StepKey { get; }

    /// <inheritdoc />
    public IReadOnlyList<string> OperationKeys => StepKey switch
    {
        "enumerate" => ["fetch", "parse-response", "paginate"],
        "check" => ["fetch", "inspect-link"],
        _ => ["fetch", "parse-response"],
    };

    /// <inheritdoc />
    public async Task<StepResult> ExecuteAsync(StepItem item, IStepContext context, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(item.Target, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return new() { Outcome = FetchOutcome.UnexpectedContent, Message = "The target is not an absolute HTTP URL." };

        var destinations = new StepDestinationPolicy(context, readers.OfType<IFetchDestinationPolicy>().FirstOrDefault());

        if (!destinations.Allows(uri))
            return new() { Outcome = FetchOutcome.NotApproved, Message = "The target is outside the source's supported public routes." };

        var response = await context.RunOperationAsync("fetch", () => fetcher.FetchAsync(new FetchRequest
        {
            Uri = uri, RobotsPolicy = context.PostSource.RobotsPolicy, MinDelay = context.Plan.Requirements.MinDelay, DestinationPolicy = destinations,
            Pace = context.Plan.Requirements.Pace,
            HtmlPrefixPolicy = StepKey == "enumerate" ? readers.OfType<IFetchHtmlPrefixPolicy>().FirstOrDefault() : null,
        }, cancellationToken), answer => new(
            answer.Outcome is FetchOutcome.Ok or FetchOutcome.Gone ? "completed" : "failed",
            Input: 1, Output: answer.Document is null ? 0 : 1,
            Message: answer.Outcome is FetchOutcome.Ok ? null : answer.Outcome.ToString(),
            HttpStatus: answer.Document?.StatusCode));
        var document = response.Document;
        var bytes = response.ResourceUsage.Bytes;
        context.Observe(new StepSignal
        {
            Outcome = response.Outcome, HttpStatus = document?.StatusCode, Bytes = bytes,
            Challenge = response.Challenge, RetryAfter = response.RetryAfter,
        });

        // A 304 replays the stored body of the last 200 from this address: readers judge it as that 200, so a reader that
        // accepts only 200 still reads an unchanged page. The fetch trace and the signal above keep the 304.
        if (response.NotModified && document is { Body.IsEmpty: false })
            document = document with { StatusCode = 200 };
        var resourceUsage = response.ResourceUsage;
        var externalKey = item.Payload is { ValueKind: System.Text.Json.JsonValueKind.Object } payload
            && payload.TryGetProperty("externalKey", out var key) && key.ValueKind == System.Text.Json.JsonValueKind.String
            ? key.GetString()! : item.Target;
        ILinkAvailabilityReader? availability = document is null ? null : readers.OfType<ILinkAvailabilityReader>()
            .FirstOrDefault(candidate => candidate.CanCheck(document));

        if (response.Outcome == FetchOutcome.Gone && document?.StatusCode is 404 or 410 && availability is not null)
        {
            LinkObservation? missing = await InspectLinkAsync(availability, document, externalKey, context, cancellationToken);

            return new()
            {
                Outcome = missing is null ? FetchOutcome.Unrecognized : FetchOutcome.Gone,
                ResourceUsage = resourceUsage, Links = missing is null ? [] : [missing],
                Message = missing is null ? "The missing response did not establish the requested source identity." : response.Message,
            };
        }
        if (response.Outcome != FetchOutcome.Ok)
            return new()
            {
                Outcome = response.Outcome, Challenge = response.Challenge, RetryAfter = response.RetryAfter,
                Message = response.Message, ResourceUsage = resourceUsage,
                Links = response.Outcome == FetchOutcome.Gone && document?.StatusCode is 404 or 410
                    ? [new() { ExternalKey = externalKey, Signal = LinkSignal.StrongNegative, Reason = $"direct_{document.StatusCode}", HttpStatus = document.StatusCode }] : [],
            };
        // A check proves only the page it asked for: a redirect to a listing or the home page says nothing about the link.
        bool landedElsewhere = document is not null && !SamePage(uri, document.FinalUrl);
        if (response.NotModified && (document is null || document.Body.IsEmpty))
        {
            if (StepKey == "check" && landedElsewhere) return Redirected(resourceUsage);

            return new()
            {
                Outcome = FetchOutcome.Ok, ResourceUsage = resourceUsage,
                Links = StepKey == "check" ? [new() { ExternalKey = externalKey, Signal = LinkSignal.Present, Reason = "seen_again", HttpStatus = 304 }] : [],
            };
        }
        if (document is null) return new() { Outcome = FetchOutcome.UnexpectedContent, ResourceUsage = resourceUsage };
        if (StepKey == "check" && availability is not null)
        {
            LinkObservation? observation = await InspectLinkAsync(availability, document, externalKey, context, cancellationToken);

            return new()
            {
                Outcome = observation is null ? FetchOutcome.Unrecognized : FetchOutcome.Ok,
                ResourceUsage = resourceUsage, Links = observation is null ? [] : [observation],
                Message = observation is null ? "The source response did not establish the known link's availability." : null,
            };
        }
        if (StepKey == "check")
        {
            if (landedElsewhere) return Redirected(resourceUsage);

            return new()
            {
                Outcome = FetchOutcome.Ok, ResourceUsage = resourceUsage,
                Links = [new() { ExternalKey = externalKey, Signal = LinkSignal.Present, Reason = "seen_again", HttpStatus = document.StatusCode }],
            };
        }

        var parsed = await context.RunOperationAsync("parse-response", async () =>
        {
            var reader = readers.FirstOrDefault(candidate => candidate.CanRead(document));

            return reader is null ? null : RefuseIncomplete(reader, await reader.ReadAsync(document, cancellationToken));
        }, result => result switch
        {
            Result<CaptureReadResult>.Success parsedResponse => new(Input: 1,
                Output: parsedResponse.Value.Captures.Count + parsedResponse.Value.Discovered.Count),
            null => new("failed", Input: 1, Message: NoReader),
            _ => new("failed", Input: 1, Message: ParseFailure((result as Result<CaptureReadResult>.Failure)?.Error.Message)),
        });

        if (parsed is null) return new() { Outcome = FetchOutcome.Unrecognized, ResourceUsage = resourceUsage, Message = NoReader };
        if (parsed is not Result<CaptureReadResult>.Success success)
        {
            // A source that marks the item removed answers 200 with a page its reader refuses; that page retires the link.
            if (StepKey == "detail" && availability is not null
                && await availability.ReadAvailabilityAsync(document, externalKey, cancellationToken) is { Signal: LinkSignal.StrongNegative } removed)
                return new() { Outcome = FetchOutcome.Gone, ResourceUsage = resourceUsage, Links = [removed] };

            return new()
            {
                Outcome = FetchOutcome.UnexpectedContent, ResourceUsage = resourceUsage,
                Message = ParseFailure((parsed as Result<CaptureReadResult>.Failure)?.Error.Message),
            };
        }

        var read = success.Value;

        if (read.Captures.Any(capture => capture.Warnings.Contains("render_required")))
            return new() { Outcome = FetchOutcome.RenderRequired, ResourceUsage = resourceUsage, Message = "The page exposes only a JavaScript shell; no renderer is bound." };

        List<StepTarget> FollowUps() => read.Discovered.Where(target => Uri.TryCreate(target.Url, UriKind.Absolute, out var found)
                    && found.IdnHost.Equals(uri.IdnHost, StringComparison.OrdinalIgnoreCase))
                .Select(target => new StepTarget
                {
                    StepKey = target.IsListing ? "enumerate" : "detail",
                    Target = target.Url,
                    Discovery = target.IsListing ? null : target,
                }).ToList();

        var next = StepKey == "enumerate"
            ? await context.RunOperationAsync("paginate", () => Task.FromResult(FollowUps()), targets =>
            {
                int pages = targets.Count(target => target.StepKey == "enumerate");
                return new(Input: read.Discovered.Count, Output: pages,
                    Message: pages == 0 ? "No continuation pages." : $"{pages} continuation pages found.");
            })
            : FollowUps();

        return new()
        {
            Outcome = FetchOutcome.Ok, ResourceUsage = resourceUsage, Captures = read.Captures,
            EnumerationComplete = StepKey == "enumerate" && read.Complete,
            Next = next,
            Links = read.Captures.Select(capture => new LinkObservation
            {
                ExternalKey = capture.ExternalKey, Signal = LinkSignal.Present, Reason = "seen_again", HttpStatus = document.StatusCode,
            }).ToList(),
        };
    }

    /// <summary>Fails a read whose capture misses a field its source always has, so no capture revision is written.</summary>
    private static Result<CaptureReadResult> RefuseIncomplete(ICaptureReader reader, Result<CaptureReadResult> read)
    {
        if (read is not Result<CaptureReadResult>.Success success) return read;

        string[] missing = [.. success.Value.Captures.SelectMany(reader.MissingFields).Distinct(StringComparer.Ordinal)];

        return missing.Length == 0 ? read : Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(
            $"The parse missed {string.Join(" and ", missing)}, which this source always has."));
    }

    private static Task<LinkObservation?> InspectLinkAsync(ILinkAvailabilityReader availability, FetchedDocument document,
        string externalKey, IStepContext context, CancellationToken ct)
        => context.RunOperationAsync("inspect-link", () => availability.ReadAvailabilityAsync(document, externalKey, ct),
            evidence => new(evidence is null ? "failed" : "completed", Input: 1, Output: evidence is null ? 0 : 1,
                Message: evidence is null ? "No availability evidence was found." : null));

    private static StepResult Redirected(FetchResourceUsage resourceUsage) => new()
    {
        Outcome = FetchOutcome.Unrecognized, ResourceUsage = resourceUsage,
        Message = "The known link redirected to another page; its availability is unknown.",
    };

    /// <summary>Tells whether a response landed on the page a step asked for: path and query after normalisation, tracking
    /// parameters, the fragment and a trailing slash ignored. Scheme and host are not compared: redirects stay on the host.</summary>
    private static bool SamePage(Uri target, Uri landed) => PageKey(target) is { } expected && expected == PageKey(landed);

    private static string? PageKey(Uri address) =>
        ReaderSupport.Url(address, address.AbsoluteUri) is { } normalized && Uri.TryCreate(normalized, UriKind.Absolute, out var page)
            ? Uri.UnescapeDataString(page.AbsolutePath.TrimEnd('/')) + Uri.UnescapeDataString(page.Query)
            : null;

    /// <summary>Keeps the reader's own reason behind a fixed prefix, on one line and at most <see cref="ReasonLimit"/> characters.</summary>
    private static string ParseFailure(string? reason)
    {
        string text = string.Join(' ', string.Concat((reason ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > ReasonLimit) text = text[..ReasonLimit].TrimEnd() + "…";

        return text.Length == 0 ? "The source document could not be parsed." : "The source document could not be parsed: " + text;
    }

    private sealed record StepDestinationPolicy(IStepContext Context, IFetchDestinationPolicy? Adapter) : IFetchDestinationPolicy
    {
        public bool Allows(Uri destination) => Context.AllowsDestination(destination) && (Adapter?.Allows(destination) ?? true);
    }
}
