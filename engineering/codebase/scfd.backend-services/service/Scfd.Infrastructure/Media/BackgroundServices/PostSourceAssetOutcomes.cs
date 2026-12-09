using WoW.Two.Sdk.Beta.Be.Foundation.Naming;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Infrastructure.Media.BackgroundServices;

/// <summary>The outcome codes a copy attempt records in <c>scfd.source_assets.outcome</c>, one per way <see cref="PostSourceAssetWorker"/>'s attempt can end.</summary>
internal static class PostSourceAssetOutcomes
{
    /// <summary>The bytes were uploaded to Files.</summary>
    public const string Copied = "copied";

    /// <summary>The URL is not parseable or the destination policy refuses it.</summary>
    public const string Rejected = "rejected";

    /// <summary>The final URL, after redirects, fails the destination policy.</summary>
    public const string RedirectedOffPolicy = "redirected_off_policy";

    /// <summary>The response is not a supported image type.</summary>
    public const string UnsupportedType = "unsupported_type";

    /// <summary>The response has no body.</summary>
    public const string Empty = "empty";

    /// <summary>The body is over the size limit.</summary>
    public const string TooLarge = "too_large";

    /// <summary>The Files upload failed.</summary>
    public const string FilesDeclined = "files_declined";

    /// <summary>The fetch did not return <see cref="FetchOutcomeType.Ok"/>: <c>fetch_</c> and the outcome's name in lower snake case
    /// (<c>fetch_gone</c>, <c>fetch_robots_disallowed</c>, <c>fetch_rate_limited</c>).</summary>
    public static string Fetch(FetchOutcomeType outcome) => "fetch_" + CaseMapper.ToSnakeCase(outcome.ToString());
}
