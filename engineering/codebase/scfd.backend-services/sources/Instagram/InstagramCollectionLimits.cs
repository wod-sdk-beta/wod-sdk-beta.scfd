using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;

/// <summary>Resolves a post budget while keeping provider pagination internal.</summary>
public static class InstagramCollectionLimits
{
    /// <summary>Holds the requested number of media records per provider call.</summary>
    public const int RequestSize = 50;

    /// <summary>Holds the default number of recent posts examined per run.</summary>
    public const int DefaultPosts = 100;

    /// <summary>Holds the maximum number of provider pages per run.</summary>
    public const int MaximumPages = PipelineConstants.MaxPagesCap;

    /// <summary>Holds the percentage of a Meta app quota at which requests pause.</summary>
    internal const int QuotaPausePercent = 80;
    /// <summary>Holds the default provider request rate in requests per hour.</summary>
    internal const int DefaultRequestsPerHour = 120;
    /// <summary>Holds the maximum allowed provider request rate in requests per hour.</summary>
    internal const int MaximumRequestsPerHour = 720;

    internal static TimeSpan RequestGap(int requestsPerHour)
    {
        int allowed = requestsPerHour is >= 1 and <= MaximumRequestsPerHour ? requestsPerHour : DefaultRequestsPerHour;
        return TimeSpan.FromMilliseconds((3_600_000 + allowed - 1) / allowed);
    }

    /// <summary>Reads the saved post budget or preserves an older pipeline's effective page-based bound.</summary>
    /// <param name="limits">The stored or frozen pipeline limits.</param>
    /// <returns>The explicit post budget, or the legacy page-size product capped by the item maximum.</returns>
    public static int PostsPerRun(PipelineLimits limits)
    {
        return limits.MaxItems
            ?? (int)Math.Min(PipelineConstants.MaxItemsCap, (long)(limits.PageSize ?? 25) * (limits.MaxPages ?? 4));
    }
}
