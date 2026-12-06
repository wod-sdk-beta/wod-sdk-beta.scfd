using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Challenges;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Passes the typed fetch policy through the same handler used by raw step clients.</summary>
internal sealed record SourceFetchMetadata(FetchOutcome Outcome, ChallengeKind? Challenge = null, TimeSpan? RetryAfter = null, string? Message = null)
{
    internal static readonly HttpRequestOptionsKey<FetchRequest> RequestKey = new("Sources.FetchRequest");
    internal static readonly HttpRequestOptionsKey<SourceFetchMetadata> ResponseKey = new("Sources.FetchResponse");
    internal static readonly HttpRequestOptionsKey<bool> BodyPrefixKey = new("Sources.BodyPrefix");

    internal static bool IsBodyPrefix(HttpResponseMessage response) =>
        response.RequestMessage?.Options.TryGetValue(BodyPrefixKey, out bool prefix) == true && prefix;
}
