using System.Net;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Holds the recorded OLX section: two listing pages and four ads, of which two can be read.</summary>
internal static class OlxPages
{
    /// <summary>Holds the first listing page.</summary>
    internal const string Listing = OlxSourceAdapter.ApartmentRentCatalog;

    /// <summary>Holds the second listing page, the last one.</summary>
    internal const string SecondListing = Listing + "?page=2";

    /// <summary>Holds an ad that answers with its page.</summary>
    internal const string Readable = "https://www.olx.uz/d/obyavlenie/kvartira-chilanzar-IDAa001.html";

    /// <summary>Holds an ad that sends on to its own new title.</summary>
    internal const string Renamed = "https://www.olx.uz/d/obyavlenie/kvartira-yunusabad-IDBb002.html";

    /// <summary>Holds the address the renamed ad answers under.</summary>
    internal const string NewName = "https://www.olx.uz/d/obyavlenie/kvartira-s-remontom-IDBb002.html";

    /// <summary>Holds an ad whose page is gone.</summary>
    internal const string Gone = "https://www.olx.uz/d/obyavlenie/kvartira-sergeli-IDCc003.html";

    /// <summary>Holds an ad that sends on to the listing, as a withdrawn one does.</summary>
    internal const string Withdrawn = "https://www.olx.uz/d/obyavlenie/kvartira-mirabad-IDDd004.html";

    private const string Robots = "https://www.olx.uz/robots.txt";

    /// <summary>Builds an origin that serves the section.</summary>
    internal static RecordedOrigin Origin()
    {
        return new RecordedOrigin()
            .Page(Robots, "User-agent: *\nDisallow: */search/\nDisallow: /*?*reason=")
            .Page(Listing, RecordedOrigin.Recorded("olx-listing-1"))
            .Page(SecondListing, RecordedOrigin.Recorded("olx-listing-2"))
            .Page(Readable, Ad(Readable, "Aa001", "Чиланзар", 700))
            .Redirect(Renamed, NewName)
            .Page(NewName, Ad(NewName, "Bb002", "Юнусабад", 550))
            .Fail(Gone, HttpStatusCode.NotFound, null)
            .Redirect(Withdrawn, Listing);
    }

    /// <summary>Builds the page of an ad.</summary>
    /// <param name="url">The address the page names as its own.</param>
    /// <param name="id">The ad's OLX id.</param>
    /// <param name="district">The district the flat is in.</param>
    /// <param name="amount">The price in conventional units.</param>
    internal static string Ad(
        string url,
        string id,
        string district,
        int amount)
    {
        return RecordedOrigin.Recorded(
            "olx-ad",
            ("url", url),
            ("id", id),
            ("district", district),
            ("amount", $"{amount}"));
    }
}
