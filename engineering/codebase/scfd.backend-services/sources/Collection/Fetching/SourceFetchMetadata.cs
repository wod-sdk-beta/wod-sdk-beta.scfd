using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents the classified outcome and diagnostics of a source fetch.</summary>
internal sealed record SourceFetchMetadata(
    FetchOutcomeType OutcomeType,
    ChallengeType? ChallengeType = null,
    TimeSpan? RetryAfter = null,
    LocalizableText? Message = null,
    bool IsDeferred = false)
{
    internal static readonly HttpRequestOptionsKey<FetchRequest> RequestKey = new("Sources.FetchRequest");
    internal static readonly HttpRequestOptionsKey<SourceFetchMetadata> ResponseKey = new("Sources.FetchResponse");
    internal static readonly HttpRequestOptionsKey<bool> BodyPrefixKey = new("Sources.BodyPrefix");
    /// <summary>The mark of a request that reads robots rules, whatever its path; a redirect may name any.</summary>
    internal static readonly HttpRequestOptionsKey<bool> RobotsKey = new("Sources.Robots");
    /// <summary>Where a read that is no direct fetch ended, after the redirects it followed by itself.</summary>
    internal static readonly HttpRequestOptionsKey<Uri> LandedKey = new("Sources.Landed");

    internal static bool IsBodyPrefix(HttpResponseMessage response) =>
        response.RequestMessage?.Options.TryGetValue(BodyPrefixKey, out bool prefix) == true && prefix;
}
