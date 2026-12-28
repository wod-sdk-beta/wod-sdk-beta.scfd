using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Readers;

/// <summary>Fetches one direct web step, selects a parser and reports refusal or link evidence unchanged.</summary>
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
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = "The target is not an absolute HTTP URL." };

        var destinations = new StepDestinationPolicy(context, readers.OfType<IFetchDestinationPolicy>().FirstOrDefault());

        if (!destinations.IsAllowed(uri))
            return new() { OutcomeType = FetchOutcomeType.NotApproved, Message = "The target is outside the source's supported public routes." };

        var response = await context.RunOperationAsync("fetch", () => fetcher.FetchAsync(new FetchRequest
        {
            Uri = uri, RobotsPolicyType = context.ContentSource.RobotsPolicyType, MinDelay = context.Plan.Requirements.MinDelay, DestinationPolicy = destinations,
            Pace = context.Plan.Requirements.Pace,
            HtmlPrefixPolicy = StepKey == "enumerate" ? readers.OfType<IFetchHtmlPrefixPolicy>().FirstOrDefault() : null,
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
        ILinkAvailabilityReader? availability = document is null ? null : readers.OfType<ILinkAvailabilityReader>()
            .FirstOrDefault(candidate => candidate.CanCheck(document));

        if (response.OutcomeType == FetchOutcomeType.Gone && document?.StatusCode is 404 or 410 && availability is not null)
        {
            LinkObservation? missing = await InspectLinkAsync(availability, document, externalKey, context, cancellationToken);

            return new()
            {
                OutcomeType = missing is null ? FetchOutcomeType.Unrecognized : FetchOutcomeType.Gone,
                ResourceUsage = resourceUsage, Links = missing is null ? [] : [missing],
                Message = missing is null ? "The missing response did not establish the requested source identity." : response.Message,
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
                Message = observation is null ? "The source response did not establish the known link's availability." : null,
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
            var reader = readers.FirstOrDefault(candidate => candidate.CanRead(document));

            return reader is null ? null : await reader.ReadWithRequiredFieldsAsync(document, cancellationToken);
        }, result => result switch
        {
            Result<CaptureReadResult>.Success parsedResponse => new(Input: 1,
                Output: parsedResponse.Value.Captures.Count + parsedResponse.Value.Discovered.Count),
            null => new(StepOperationStatus.Failed, Input: 1, Message: NoReader),
            _ => new(StepOperationStatus.Failed, Input: 1,
                Message: ParseFailure((result as Result<CaptureReadResult>.Failure)?.Error.Message)),
        });

        if (parsed is null) return new() { OutcomeType = FetchOutcomeType.Unrecognized, ResourceUsage = resourceUsage, Message = NoReader };
        if (parsed is not Result<CaptureReadResult>.Success success)
        {
            // A source that marks the item removed answers 200 with a page its reader refuses; that retires the link.
            if (StepKey == "detail" && availability is not null
                && await availability.ReadAvailabilityAsync(document, externalKey, cancellationToken) is { SignalType: LinkSignalType.StrongNegative } removed)
                return new() { OutcomeType = FetchOutcomeType.Gone, ResourceUsage = resourceUsage, Links = [removed with { ObservedAtUtc = document.FetchedAtUtc }] };

            return new()
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = resourceUsage,
                Message = ParseFailure((parsed as Result<CaptureReadResult>.Failure)?.Error.Message),
            };
        }

        var read = success.Value;

        if (read.Captures.Any(capture => capture.Warnings.Contains("render_required")))
            return new() { OutcomeType = FetchOutcomeType.RenderRequired, ResourceUsage = resourceUsage, Message = "The page exposes only a JavaScript shell; no renderer is bound." };

        List<StepTarget> FollowUps() => read.Discovered.Where(target => Uri.TryCreate(target.Url, UriKind.Absolute, out var found)
                    && found.IdnHost.Equals(uri.IdnHost, StringComparison.OrdinalIgnoreCase))
                .Select(target => new StepTarget
                {
                    StepKey = target.IsListing ? "enumerate" : "detail",
                    Target = target.Url,
                    // The detail step proves its page's identity by the same key a check does.
                    Payload = !target.IsListing && target.ExternalKey is { } key ? JsonSerializer.SerializeToElement(new { externalKey = key }) : null,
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
            OutcomeType = FetchOutcomeType.Ok, ResourceUsage = resourceUsage, Captures = read.Captures,
            IsEnumerationComplete = StepKey == "enumerate" && read.IsComplete,
            Next = next,
            Links = read.Captures.Select(capture => new LinkObservation
            {
                ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = document.StatusCode,
                ObservedAtUtc = capture.CapturedAtUtc,
            }).ToList(),
        };
    }

    private static Task<LinkObservation?> InspectLinkAsync(ILinkAvailabilityReader availability, FetchedDocument document,
        string externalKey, IStepContext context, CancellationToken ct)
        => context.RunOperationAsync("inspect-link", async () => await availability.ReadAvailabilityAsync(document, externalKey, ct) is { } observation
                ? observation with { ObservedAtUtc = document.FetchedAtUtc } : null,
            evidence => new(evidence is null ? StepOperationStatus.Failed : StepOperationStatus.Completed,
                Input: 1, Output: evidence is null ? 0 : 1,
                Message: evidence is null ? "No availability evidence was found." : null));

    private static StepResult Redirected(FetchResourceUsage resourceUsage) => new()
    {
        OutcomeType = FetchOutcomeType.Unrecognized, ResourceUsage = resourceUsage,
        Message = "The known link redirected to another page; its availability is unknown.",
    };

    /// <summary>Tells whether a response landed on the page the step asked for, scheme and host aside.</summary>
    private static bool IsSamePage(Uri target, Uri landed) => PageKey(target) is { } expected && expected == PageKey(landed);

    private static string? PageKey(Uri address) =>
        ReaderSupport.Url(address, address.AbsoluteUri) is { } normalized && Uri.TryCreate(normalized, UriKind.Absolute, out var page)
            ? Uri.UnescapeDataString(page.AbsolutePath.TrimEnd('/')) + Uri.UnescapeDataString(page.Query)
            : null;

    /// <summary>Keeps the reader's reason on one line within <see cref="ReasonLimit"/> characters.</summary>
    private static string ParseFailure(string? reason)
    {
        string text = string.Join(' ', string.Concat((reason ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > ReasonLimit) text = TextExtensions.Cut(text, ReasonLimit).TrimEnd() + "…";

        return text.Length == 0 ? "The source document could not be parsed." : "The source document could not be parsed: " + text;
    }

    private sealed record StepDestinationPolicy(IStepContext Context, IFetchDestinationPolicy? Adapter) : IFetchDestinationPolicy
    {
        /// <inheritdoc />
        public bool IsAllowed(Uri destination) => Context.IsDestinationAllowed(destination) && (Adapter?.IsAllowed(destination) ?? true);
    }
}
