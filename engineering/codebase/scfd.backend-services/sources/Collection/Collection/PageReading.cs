using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Turns a fetched or rendered page into a collected page through the reader and its checks.</summary>
internal static class PageReading
{
    internal const string RenderRequiredWarning = "render_required";
    private const int ReasonLimit = 300;

    internal static bool IsWebUrl(Uri url) => url.IsAbsoluteUri && url.Scheme is "http" or "https" && url.UserInfo.Length == 0;

    /// <summary>Checks the target and its route before anything is sent.</summary>
    internal static CollectedPage? Refuse(PageCollectionRequest request, out IFetchDestinationPolicy? destinations)
    {
        destinations = request.DestinationPolicy ?? request.Readers.OfType<IFetchDestinationPolicy>().FirstOrDefault();
        if (!IsWebUrl(request.Url))
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = "The target is not an absolute HTTP URL." };

        return destinations is not null && !destinations.IsAllowed(request.Url)
            ? new() { OutcomeType = FetchOutcomeType.NotApproved, Message = "The target is outside the source's supported public routes." }
            : null;
    }

    internal static async Task<CollectedPage> ReadAsync(FetchResponse response, PageCollectionRequest request, bool rendered,
        CancellationToken cancellationToken)
    {
        var document = response.Document;
        // A 304 replays the last 200's stored body, so a reader that accepts only 200 still reads an unchanged page.
        if (response.IsNotModified && document is { Body.IsEmpty: false })
            document = document with { StatusCode = 200 };
        var resourceUsage = response.ResourceUsage;
        string externalKey = request.ExternalKey ?? request.Url.AbsoluteUri;
        var availability = document is null ? null : request.Readers.OfType<ILinkAvailabilityReader>().FirstOrDefault(candidate => candidate.CanCheck(document));
        bool missing = response.OutcomeType == FetchOutcomeType.Gone && document?.StatusCode is 404 or 410;

        if (missing && availability is not null)
        {
            var evidence = await availability.ReadAvailabilityAsync(document!, externalKey, cancellationToken);
            return evidence is null
                ? new() { OutcomeType = FetchOutcomeType.Unrecognized, Document = document, ResourceUsage = resourceUsage, Message = "The missing response did not establish the requested source identity." }
                : new() { OutcomeType = FetchOutcomeType.Gone, Document = document, ResourceUsage = resourceUsage, Link = evidence, Message = response.Message };
        }
        if (response.OutcomeType != FetchOutcomeType.Ok)
            return new()
            {
                OutcomeType = response.OutcomeType, Document = document, ChallengeType = response.ChallengeType, RetryAfter = response.RetryAfter,
                IsDeferred = response.IsDeferred, Message = response.Message, ResourceUsage = resourceUsage,
                Link = missing ? new() { ExternalKey = externalKey, SignalType = LinkSignalType.StrongNegative, Reason = $"direct_{document!.StatusCode}", HttpStatus = document.StatusCode } : null,
            };
        if (response.IsNotModified && (document is null || document.Body.IsEmpty))
            return new() { OutcomeType = FetchOutcomeType.Ok, Document = document, Read = new(), ResourceUsage = resourceUsage };
        if (document is null)
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = resourceUsage, Message = "The source answered without a document." };

        var reader = request.Readers.FirstOrDefault(candidate => candidate.CanRead(document));
        if (reader is null)
            return new() { OutcomeType = FetchOutcomeType.Unrecognized, Document = document, ResourceUsage = resourceUsage, Message = "No reader understood the response." };
        var read = await reader.ReadWithRequiredFieldsAsync(document, cancellationToken);
        if (read is not Result<CaptureReadResult>.Success parsed)
        {
            // A source that marks the item removed answers 200 with a page its reader refuses; that ad is gone.
            if (!request.IsListing && availability is not null
                && await availability.ReadAvailabilityAsync(document, externalKey, cancellationToken) is { SignalType: LinkSignalType.StrongNegative } removed)
                return new() { OutcomeType = FetchOutcomeType.Gone, Document = document, ResourceUsage = resourceUsage, Link = removed };

            return new()
            {
                OutcomeType = FetchOutcomeType.UnexpectedContent, Document = document, ResourceUsage = resourceUsage,
                Message = ParseFailure((read as Result<CaptureReadResult>.Failure)?.Error.Message),
            };
        }
        if (parsed.Value.Captures.Any(capture => capture.Warnings.Contains(RenderRequiredWarning)))
            return rendered
                ? new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Document = document, ResourceUsage = resourceUsage, Message = "The rendered page still shows only a JavaScript shell." }
                : new() { OutcomeType = FetchOutcomeType.RenderRequired, Document = document, ResourceUsage = resourceUsage, Message = "The page exposes only a JavaScript shell; read it with a browser-rendered broker." };

        return new() { OutcomeType = FetchOutcomeType.Ok, Document = document, Read = parsed.Value, ResourceUsage = resourceUsage };
    }

    /// <summary>Keeps the reader's own reason behind a fixed prefix, on one line and at most 300 characters.</summary>
    private static string ParseFailure(string? reason)
    {
        string text = string.Join(' ', string.Concat((reason ?? string.Empty).Select(character => char.IsControl(character) ? ' ' : character))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (text.Length > ReasonLimit) text = TextExtensions.Cut(text, ReasonLimit).TrimEnd() + "…";

        return text.Length == 0 ? "The source document could not be parsed." : "The source document could not be parsed: " + text;
    }
}
