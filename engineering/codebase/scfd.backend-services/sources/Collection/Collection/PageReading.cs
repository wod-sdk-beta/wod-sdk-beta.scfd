using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection.Extensions;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Turns a fetched or rendered page into a collected page through the reader and its checks.</summary>
internal static class PageReading
{
    internal const string RenderRequiredWarning = "render_required";

    internal static bool IsWebUrl(Uri url)
    {
        return url.IsAbsoluteUri && url.Scheme is "http" or "https" && url.UserInfo.Length == 0;
    }

    /// <summary>Checks the target and its route before anything is sent.</summary>
    internal static CollectedPage? Refuse(PageCollectionRequest request, out IFetchDestinationPolicy? destinations)
    {
        destinations = request.DestinationPolicy ?? request.Readers.OfType<IFetchDestinationPolicy>().FirstOrDefault();
        if (!IsWebUrl(request.Url))
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Message = PageTexts.AddressNotAbsolute.ToText() };

        return destinations is not null && !destinations.IsAllowed(request.Url)
            ? new() { OutcomeType = FetchOutcomeType.NotApproved, Message = PageTexts.AddressOffRoute.ToText() }
            : null;
    }

    internal static async Task<CollectedPage> ReadAsync(
        FetchResponse response,
        PageCollectionRequest request,
        bool rendered,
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
                ? new() { OutcomeType = FetchOutcomeType.Unrecognized, Document = document, ResourceUsage = resourceUsage, Message = PageTexts.MissingUnproven.ToText() }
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
            return new() { OutcomeType = FetchOutcomeType.UnexpectedContent, ResourceUsage = resourceUsage, Message = PageTexts.DocumentMissing.ToText() };

        var reader = request.Readers.FirstOrDefault(candidate => candidate.CanRead(document));
        if (reader is null)
            return new() { OutcomeType = FetchOutcomeType.Unrecognized, Document = document, ResourceUsage = resourceUsage, Message = PageTexts.ReaderMissing.ToText() };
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
                Message = PageTexts.ParseFailure((read as Result<CaptureReadResult>.Failure)?.Error),
            };
        }
        if (parsed.Value.Captures.Any(capture => capture.Warnings.Contains(RenderRequiredWarning)))
            return rendered
                ? new() { OutcomeType = FetchOutcomeType.UnexpectedContent, Document = document, ResourceUsage = resourceUsage, Message = PageTexts.RenderedEmpty.ToText() }
                : new() { OutcomeType = FetchOutcomeType.RenderRequired, Document = document, ResourceUsage = resourceUsage, Message = PageTexts.RenderNeeded.ToText() };

        return new() { OutcomeType = FetchOutcomeType.Ok, Document = document, Read = parsed.Value, ResourceUsage = resourceUsage };
    }
}
