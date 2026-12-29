using System.Net;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents a direct page fetch request.</summary>
public sealed record FetchRequest
{
    /// <summary>Gets the page URL.</summary>
    public required Uri Uri { get; init; }

    /// <summary>Gets whether the source obeys the host's robots policy.</summary>
    public RobotsPolicyType RobotsPolicyType { get; init; } = RobotsPolicyType.Obey;

    /// <summary>Gets the source's minimum gap between requests.</summary>
    public TimeSpan? MinDelay { get; init; }

    /// <summary>Gets the pipeline's request pacing, when specified.</summary>
    public RequestPace? Pace { get; init; }

    /// <summary>Gets how many requests the fetch may send, robots and redirects included; null sets no limit.</summary>
    public int? MaxRequests { get; init; }

    /// <summary>Gets the run's anonymous cookie jar, when one is used.</summary>
    public CookieContainer? Cookies { get; init; }

    /// <summary>Gets the source's optional destination policy.</summary>
    public IFetchDestinationPolicy? DestinationPolicy { get; init; }

    /// <summary>Gets the source's optional policy for reading an HTML body prefix.</summary>
    public IFetchHtmlPrefixPolicy? HtmlPrefixPolicy { get; init; }

    /// <summary>Gets whether to cache the response in SCFD's conditional page cache.</summary>
    public bool ShouldCacheResponse { get; init; } = true;
}
