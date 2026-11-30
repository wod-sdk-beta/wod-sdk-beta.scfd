using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Sources.Collection;

/// <summary>Turns a fetched or rendered page into a collected page: availability evidence, the reader, the shell check.</summary>
internal static class PageReading
{
    internal const string RenderRequiredWarning = "render_required";

    internal static bool IsWebUrl(Uri url) => url.IsAbsoluteUri && url.Scheme is "http" or "https" && url.UserInfo.Length == 0;

    /// <summary>Checks the target and its route before anything is sent.</summary>
    internal static CollectedPage? Refuse(PageCollectionRequest request, out IFetchDestinationPolicy? destinations)
    {
        destinations = request.DestinationPolicy ?? request.Readers.OfType<IFetchDestinationPolicy>().FirstOrDefault();
        if (!IsWebUrl(request.Url))
            return new() { Outcome = FetchOutcome.UnexpectedContent, Message = "The target is not an absolute HTTP URL." };

        return destinations is not null && !destinations.Allows(request.Url)
            ? new() { Outcome = FetchOutcome.NotApproved, Message = "The target is outside the source's supported public routes." }
            : null;
    }

    internal static async Task<CollectedPage> ReadAsync(FetchResponse response, PageCollectionRequest request, bool rendered,
        CancellationToken cancellationToken)
    {
        var document = response.Document;
        var usage = response.Usage;
        string externalKey = request.ExternalKey ?? request.Url.AbsoluteUri;
        var availability = document is null ? null : request.Readers.OfType<ILinkAvailabilityReader>().FirstOrDefault(candidate => candidate.CanCheck(document));
        bool missing = response.Outcome == FetchOutcome.Gone && document?.StatusCode is 404 or 410;

        if (missing && availability is not null)
        {
            var evidence = await availability.ReadAvailabilityAsync(document!, externalKey, cancellationToken);
            return evidence is null
                ? new() { Outcome = FetchOutcome.Unrecognized, Document = document, Usage = usage, Message = "The missing response did not establish the requested source identity." }
                : new() { Outcome = FetchOutcome.Gone, Document = document, Usage = usage, Link = evidence, Message = response.Message };
        }
        if (response.Outcome != FetchOutcome.Ok)
            return new()
            {
                Outcome = response.Outcome, Document = document, Challenge = response.Challenge, RetryAfter = response.RetryAfter,
                Message = response.Message, Usage = usage,
                Link = missing ? new() { ExternalKey = externalKey, Signal = LinkSignal.StrongNegative, Reason = $"direct_{document!.StatusCode}", HttpStatus = document.StatusCode } : null,
            };
        if (response.NotModified && (document is null || document.Body.IsEmpty))
            return new() { Outcome = FetchOutcome.Ok, Document = document, Read = new(), Usage = usage };
        if (document is null)
            return new() { Outcome = FetchOutcome.UnexpectedContent, Usage = usage, Message = "The source answered without a document." };

        var reader = request.Readers.FirstOrDefault(candidate => candidate.CanRead(document));
        if (reader is null)
            return new() { Outcome = FetchOutcome.Unrecognized, Document = document, Usage = usage, Message = "No reader understood the response." };
        if (await reader.ReadAsync(document, cancellationToken) is not Result<CaptureReadResult>.Success parsed)
            return new() { Outcome = FetchOutcome.UnexpectedContent, Document = document, Usage = usage, Message = "The source document could not be parsed." };
        if (parsed.Value.Captures.Any(capture => capture.Warnings.Contains(RenderRequiredWarning)))
            return rendered
                ? new() { Outcome = FetchOutcome.UnexpectedContent, Document = document, Usage = usage, Message = "The rendered page still shows only a JavaScript shell." }
                : new() { Outcome = FetchOutcome.RenderRequired, Document = document, Usage = usage, Message = "The page exposes only a JavaScript shell; read it with a browser-rendered broker." };

        return new() { Outcome = FetchOutcome.Ok, Document = document, Read = parsed.Value, Usage = usage };
    }
}
