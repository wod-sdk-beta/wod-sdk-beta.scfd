using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Fetches one direct web step, selects a parser and reports refusal or link evidence unchanged.</summary>
public sealed class GenericStepBroker : IStepBroker
{

    private readonly IPageFetcher _fetcher;
    private readonly IReadOnlyList<ICaptureReader> _readers;

    /// <summary>Creates a broker for one adapter step.</summary>
    /// <param name="adapterKey">The generic family adapter's key.</param>
    /// <param name="stepKey">The enumerate, detail or check step.</param>
    /// <param name="fetcher">The direct, paced and policy-aware fetcher.</param>
    /// <param name="readers">The generic parsers, in precedence order.</param>
    public GenericStepBroker(
        string adapterKey,
        string stepKey,
        IPageFetcher fetcher,
        IEnumerable<ICaptureReader> readers)
    {
        AdapterKey = adapterKey;
        StepKey = stepKey;
        _fetcher = fetcher;
        _readers = readers.ToList();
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
    public async Task<StepResult> ExecuteAsync(
        StepItem item,
        IStepContext context,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(item.Target, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = PageTexts.AddressNotAbsolute.ToText() };

        var destinations = new StepDestinationPolicy(context, _readers.OfType<IFetchDestinationPolicy>().FirstOrDefault());

        if (!destinations.IsAllowed(uri))
            return new() { OutcomeType = FetchOutcomeType.NotApproved, Message = PageTexts.AddressOffRoute.ToText() };

        var response = await context.RunOperationAsync("fetch", () => _fetcher.FetchAsync(new FetchRequest
        {
            Uri = uri, RobotsPolicyType = context.ContentSource.RobotsPolicyType, MinDelay = context.Plan.Requirements.MinDelay, DestinationPolicy = destinations,
            Pace = context.Plan.Requirements.Pace, MaxRequests = context.RequestsLeft,
            HtmlPrefixPolicy = StepKey == "enumerate" ? _readers.OfType<IFetchHtmlPrefixPolicy>().FirstOrDefault() : null,
        }, cancellationToken), answer => new(
            answer.OutcomeType is FetchOutcomeType.Ok or FetchOutcomeType.Gone ? StepOperationStatus.Completed : StepOperationStatus.Failed,
            Input: 1, Output: answer.Document is null ? 0 : 1,
            Message: answer.OutcomeType is FetchOutcomeType.Ok ? null : answer.OutcomeType.ToString(),
            HttpStatus: answer.Document?.StatusCode));
        var document = response.Document;
        var bytes = response.ResourceUsage.Bytes;
        context.Observe(new StepSignal
        {
            OutcomeType = response.OutcomeType, HttpStatus = document?.StatusCode, Requests = response.ResourceUsage.Requests, Bytes = bytes,
            ChallengeType = response.ChallengeType, RetryAfter = response.RetryAfter,
        });

        // A 304 replays the last 200's stored body, so a reader that accepts only 200 still reads an unchanged page.
        if (response.IsNotModified && document is { Body.IsEmpty: false })
            document = document with { StatusCode = 200 };
        var resourceUsage = response.ResourceUsage;
        var externalKey = item.Payload is { ValueKind: System.Text.Json.JsonValueKind.Object } payload
            && payload.TryGetProperty("externalKey", out var key) && key.ValueKind == System.Text.Json.JsonValueKind.String
            ? key.GetString()! : item.Target;
        ILinkAvailabilityReader? availability = document is null ? null : _readers.OfType<ILinkAvailabilityReader>()
            .FirstOrDefault(candidate => candidate.CanCheck(document));

        if (response.OutcomeType == FetchOutcomeType.Gone && document?.StatusCode is 404 or 410 && availability is not null)
        {
            LinkObservation? missing = await InspectLinkAsync(availability, document, externalKey, context, cancellationToken);

            return new()
            {
                OutcomeType = missing is null ? FetchOutcomeType.Unrecognized : FetchOutcomeType.Gone,
                ResourceUsage = resourceUsage, Links = missing is null ? [] : [missing],
                Message = missing is null ? PageTexts.MissingUnproven.ToText() : response.Message,
            };
        }
        if (response.OutcomeType != FetchOutcomeType.Ok)
            return new()
            {
                OutcomeType = response.OutcomeType, ChallengeType = response.ChallengeType, RetryAfter = response.RetryAfter,
                IsDeferred = response.IsDeferred, Message = response.Message, ResourceUsage = resourceUsage,
                Links = response.OutcomeType == FetchOutcomeType.Gone && document?.StatusCode is 404 or 410
                    ? [new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = $"direct_{document.StatusCode}", HttpStatus = document.StatusCode, ObservedAtUtc = document.FetchedAtUtc }] : [],
            };
        // A check proves only the page it asked for: a redirect elsewhere says nothing about the link.
        bool landedElsewhere = document is not null && !IsSamePage(uri, document.FinalUrl);
        if (response.IsNotModified && (document is null || document.Body.IsEmpty))
        {
            if (StepKey == "check" && landedElsewhere) return Redirected(resourceUsage);

            return new()
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = resourceUsage,
                Links = StepKey == "check" ? [new() { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 304, ObservedAtUtc = document?.FetchedAtUtc }] : [],
            };
        }
        if (document is null) return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = resourceUsage };
        if (StepKey == "check" && availability is not null)
        {
            LinkObservation? observation = await InspectLinkAsync(availability, document, externalKey, context, cancellationToken);

            return new()
            {
                OutcomeType = observation is null ? FetchOutcomeType.Unrecognized : FetchOutcomeType.Ok,
                ResourceUsage = resourceUsage, Links = observation is null ? [] : [observation],
                Message = observation is null ? ReadingTexts.AvailabilityUnproven.ToText() : null,
            };
        }
        if (StepKey == "check")
        {
            if (landedElsewhere) return Redirected(resourceUsage);

            return new()
            {
                OutcomeType = FetchOutcomeType.Ok, ResourceUsage = resourceUsage,
                Links = [new() { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = document.StatusCode, ObservedAtUtc = document.FetchedAtUtc }],
            };
        }

        var parsed = await context.RunOperationAsync("parse-response", async () =>
        {
            var reader = _readers.FirstOrDefault(candidate => candidate.CanRead(document));

            return reader is null ? null : await reader.ReadWithRequiredFieldsAsync(document, cancellationToken);
        }, result => result switch
        {
            Result<CaptureReadResult>.Success parsedResponse => new(Input: 1,
                Output: parsedResponse.Value.Captures.Count + parsedResponse.Value.Discovered.Count),
            null => new(StepOperationStatus.Failed, Input: 1, Message: ReadingTexts.ReaderMissing.ToText()),
            _ => new(StepOperationStatus.Failed, Input: 1,
                Message: PageTexts.ParseFailure((result as Result<CaptureReadResult>.Failure)?.Error)),
        });

        if (parsed is null) return new() { OutcomeType = FetchOutcomeType.Unrecognized, ResourceUsage = resourceUsage, Message = ReadingTexts.ReaderMissing.ToText() };
        if (parsed is not Result<CaptureReadResult>.Success success)
        {
            // A source that marks the item removed answers 200 with a page its reader refuses; that retires the link.
            if (StepKey == "detail" && availability is not null
                && await availability.ReadAvailabilityAsync(document, externalKey, cancellationToken) is { SignalType: LinkSignalType.StrongNegative } removed)
                return new() { OutcomeType = FetchOutcomeType.Gone, ResourceUsage = resourceUsage, Links = [removed with { ObservedAtUtc = document.FetchedAtUtc }] };

            return new()
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = resourceUsage,
                Message = PageTexts.ParseFailure((parsed as Result<CaptureReadResult>.Failure)?.Error),
            };
        }

        var read = success.Value;

        if (read.Captures.Any(capture => capture.Warnings.Contains("render_required")))
            return new() { OutcomeType = FetchOutcomeType.RenderRequired, ResourceUsage = resourceUsage, Message = ReadingTexts.RendererUnbound.ToText() };

        List<StepTarget> FollowUps()
        {
            return read.Discovered.Where(target => Uri.TryCreate(target.Url, UriKind.Absolute, out var found)
                        && found.IdnHost.Equals(uri.IdnHost, StringComparison.OrdinalIgnoreCase))
                    .Select(target => new StepTarget
                    {
                        StepKey = target.IsListing ? "enumerate" : "detail",
                        Target = target.Url,
                        // The detail step proves its page's identity by the same key a check does.
                        Payload = !target.IsListing && target.ExternalKey is { } key ? JsonSerializer.SerializeToElement(new { externalKey = key }) : null,
                        Discovery = target.IsListing ? null : target,
                    }).ToList();
        }

        var next = StepKey == "enumerate"
            ? await context.RunOperationAsync("paginate", () => Task.FromResult(FollowUps()), targets =>
            {
                int pages = targets.Count(target => target.StepKey == "enumerate");
                return new(Input: read.Discovered.Count, Output: pages,
                    Message: pages == 0 ? ReadingTexts.NoContinuation.ToText() : ReadingTexts.ContinuationFound.ToText([("count", pages)]));
            })
            : FollowUps();

        return new()
        {
            OutcomeType = FetchOutcomeType.Ok, ResourceUsage = resourceUsage, Captures = read.Captures,
            Next = next,
            Links = read.Captures.Select(capture => new LinkObservation
            {
                ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = document.StatusCode,
                ObservedAtUtc = capture.CapturedAtUtc,
            }).ToList(),
        };
    }

    private static Task<LinkObservation?> InspectLinkAsync(
        ILinkAvailabilityReader availability,
        FetchedDocument document,
        string externalKey,
        IStepContext context,
        CancellationToken ct)
    {
        return context.RunOperationAsync("inspect-link", async () => await availability.ReadAvailabilityAsync(document, externalKey, ct) is { } observation
                ? observation with { ObservedAtUtc = document.FetchedAtUtc } : null,
            evidence => new(evidence is null ? StepOperationStatus.Failed : StepOperationStatus.Completed,
                Input: 1, Output: evidence is null ? 0 : 1,
                Message: evidence is null ? ReadingTexts.AvailabilityMissing.ToText() : null));
    }

    private static StepResult Redirected(FetchResourceUsage resourceUsage)
    {
        return new()
        {
            OutcomeType = FetchOutcomeType.Unrecognized, ResourceUsage = resourceUsage,
            Message = ReadingTexts.LinkRedirected.ToText(),
        };
    }

    /// <summary>Tells whether a response landed on the page the step asked for, scheme and host aside.</summary>
    private static bool IsSamePage(Uri target, Uri landed)
    {
        return PageKey(target) is { } expected && expected == PageKey(landed);
    }

    private static string? PageKey(Uri address)
    {
        return ReaderSupport.Url(address, address.AbsoluteUri) is { } normalized && Uri.TryCreate(normalized, UriKind.Absolute, out var page)
            ? Uri.UnescapeDataString(page.AbsolutePath.TrimEnd('/')) + Uri.UnescapeDataString(page.Query)
            : null;
    }

    private sealed record StepDestinationPolicy(IStepContext Context, IFetchDestinationPolicy? Adapter) : IFetchDestinationPolicy
    {
        /// <inheritdoc />
        public bool IsAllowed(Uri destination)
        {
            return Context.IsDestinationAllowed(destination) && (Adapter?.IsAllowed(destination) ?? true);
        }
    }
}
