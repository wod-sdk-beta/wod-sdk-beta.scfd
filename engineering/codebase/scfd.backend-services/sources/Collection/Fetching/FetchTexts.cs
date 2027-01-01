using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds what a fetch says when it ends without a page.</summary>
internal static class FetchTexts
{
    /// <summary>Holds the text for a page the run had no request left for.</summary>
    internal static readonly ErrorText BudgetSpent = new("fetches.budget_spent",
        "The request budget was spent before the page was read.");

    /// <summary>Holds the text for a route that does not reach the address.</summary>
    internal static readonly ErrorText RouteForbidden = new("fetches.route_forbidden",
        "Configured route does not allow the destination.");

    /// <summary>Holds the text for a host whose pace does not fit one fetch.</summary>
    internal static readonly ErrorText PaceTooSlow = new("fetches.pace_too_slow",
        "The host's pace is too slow to finish this read in one fetch.");

    /// <summary>Holds the text for a host whose robots.txt did not answer.</summary>
    internal static readonly ErrorText RobotsSilent = new("fetches.robots_no_answer",
        "The host's robots.txt did not answer.");

    /// <summary>Holds the text for a fetch that took too long.</summary>
    internal static readonly ErrorText DeadlineExpired = new("fetches.deadline_expired",
        "Direct fetch deadline expired.");

    /// <summary>Holds the text for a connection that failed.</summary>
    internal static readonly ErrorText ConnectionFailed = new("fetches.connection_failed", "Direct connection failed.");

    /// <summary>Holds the text for robots rules that cannot be read now.</summary>
    internal static readonly ErrorText RobotsUnavailable = new("fetches.robots_unavailable",
        "Robots policy is temporarily unavailable.");

    /// <summary>Holds the text for a path the robots rules close.</summary>
    internal static readonly ErrorText RobotsDisallowed = new("fetches.robots_disallowed",
        "Host robots policy disallows this path.");

    /// <summary>Holds the text for a robots request sent to another host.</summary>
    internal static readonly ErrorText RobotsLeftHost = new("fetches.robots_left_host",
        "Robots redirect left the source host.");

    /// <summary>Holds the text for a robots request the host refused.</summary>
    internal static readonly ErrorText RobotsRefused = new("fetches.robots_refused", "Robots request was refused.");

    /// <summary>Holds the text for a body the fetcher cannot decode.</summary>
    internal static readonly ErrorText EncodingUnreadable = new("fetches.encoding_unreadable",
        "The response used a content encoding the fetcher cannot decode, or its encoded body was corrupt.");

    /// <summary>Holds the text for a read that is no web page.</summary>
    internal static readonly ErrorText ReadUnsupported = new("fetches.read_unsupported",
        "Only absolute HTTP(S) page reads are supported.");

    /// <summary>Holds the text for a page the source does not permit.</summary>
    internal static readonly ErrorText PageNotPermitted = new("fetches.page_not_permitted",
        "The source does not permit this page route.");

    /// <summary>Holds the text for a route or session that is not there.</summary>
    internal static readonly ErrorText RouteUnavailable = new("fetches.route_unavailable",
        "The configured route or session is unavailable. Check its provider settings.");

    /// <summary>Holds the text for an address outside the public network.</summary>
    internal static readonly ErrorText AddressNotPublic = new("fetches.address_not_public",
        "Destination failed the public-network policy.");

    /// <summary>Holds the text for a response over the byte limit.</summary>
    internal static readonly ErrorText BodyTooLarge = new("fetches.body_too_large",
        "Response exceeded the configured byte limit.");

    /// <summary>Holds the text for a redirect that is not followed.</summary>
    internal static readonly ErrorText RedirectRefused = new("fetches.redirect_refused",
        "Redirect left the source host or violated its transport policy.");

    /// <summary>Holds the text for a page put off for the host's pace.</summary>
    internal static readonly ErrorText NotAsked = new("fetches.not_asked",
        "The host's next start is too far off; the page was not requested.");

    /// <summary>Holds the text for a host that is still paused.</summary>
    internal static readonly ErrorText HostPaused = new("fetches.host_paused",
        "Host remains paused after its previous response.");

    /// <summary>Holds the text for a rendered read that left the host.</summary>
    internal static readonly ErrorText LeftHost = new("fetches.left_host", "The read left the source host.");
}
