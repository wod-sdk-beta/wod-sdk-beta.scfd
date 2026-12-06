using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Fetching;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection;

/// <summary>Describes one page a collector reads and the readers that may parse it.</summary>
public sealed record PageCollectionRequest
{
    /// <summary>Gets the page to read, an absolute HTTP(S) URL.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the registry's readers, in precedence order; the first that can read the page parses it. A reader that is
    /// also an <see cref="IFetchDestinationPolicy"/>, <see cref="IFetchHtmlPrefixPolicy"/> or <see cref="ILinkAvailabilityReader"/>
    /// serves that role too.</summary>
    public required IReadOnlyList<ICaptureReader> Readers { get; init; }

    /// <summary>Gets whether the page is a catalog page, which may stop reading early once the reader has what it needs.</summary>
    public bool IsListing { get; init; }

    /// <summary>Gets the ad's registry id, which a missing page's availability evidence is checked against; the URL by default.</summary>
    public string? ExternalKey { get; init; }

    /// <summary>Gets the routes the page and its redirects must stay on; the first reader's policy by default.</summary>
    public IFetchDestinationPolicy? DestinationPolicy { get; init; }

    /// <summary>Gets the robots policy.</summary>
    public RobotsPolicy RobotsPolicy { get; init; } = RobotsPolicy.Obey;

    /// <summary>Gets the registry's own minimum gap between requests to the host, over the fetch default.</summary>
    public TimeSpan? MinDelay { get; init; }

    /// <summary>Gets the pipeline's own pace, when it fetches in parallel.</summary>
    public RequestPace? Pace { get; init; }
}
