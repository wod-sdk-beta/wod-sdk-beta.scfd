using System.Net;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Holds the recorded Afisha fashion section: one listing of nine dated articles, six of them readable.</summary>
internal static class AfishaPages
{
    /// <summary>Holds the section's listing, its only page.</summary>
    internal const string Listing = "https://www.afisha.uz/ru/fashion";

    /// <summary>Holds an article under the date alone, without its section.</summary>
    internal const string WithoutSection = "https://www.afisha.uz/ru/2026/11/09/city-fashion-night";

    /// <summary>Holds an article that answers with its page.</summary>
    internal const string Readable = Listing + "/2026/11/14/runway-week-closing";

    /// <summary>Holds an article that moved to another address.</summary>
    internal const string Moved = Listing + "/2026/11/13/designer-market";

    /// <summary>Holds the address the moved article answers under.</summary>
    internal const string NewAddress = "https://www.afisha.uz/ru/2026/11/13/designer-market";

    /// <summary>Holds an article whose page is gone.</summary>
    internal const string Gone = Listing + "/2026/11/12/textile-open-call";

    /// <summary>Holds an article that sends on to the section, as a withdrawn one does.</summary>
    internal const string Withdrawn = Listing + "/2026/11/11/student-collections";

    private const string Robots = "https://www.afisha.uz/robots.txt";

    private static readonly string[] Others = ["2026/11/10/atlas-workshop", "2026/11/08/vintage-fair", "2026/11/06/accessories-talk", "2026/11/04/ikat-showcase"];

    /// <summary>Builds an origin that serves the section.</summary>
    internal static RecordedOrigin Origin()
    {
        var origin = new RecordedOrigin()
            .Page(Robots, "User-agent: *\nDisallow: /api\nDisallow: /_next")
            .Page(Listing, RecordedListing())
            .Redirect(Moved, NewAddress)
            .Fail(Gone, HttpStatusCode.NotFound, null)
            .Redirect(Withdrawn, Listing);
        foreach (string article in Others.Select(other => Listing + "/" + other).Concat([Readable, WithoutSection, NewAddress]))
            origin.Page(article, Article(article));

        return origin;
    }

    /// <summary>Builds an article's page, whose event starts in December on the day its address names in November.</summary>
    /// <param name="url">The article's address.</param>
    internal static string Article(string url)
    {
        string[] parts = url.Split('/');

        return RecordedOrigin.Recorded("afisha-article", ("url", url), ("title", "Fixture " + parts[^1].Replace('-', ' ')), ("day", "2026-12-" + parts[^2]));
    }

    /// <summary>Reads the recorded listing and adds a card that links an article under its date alone.</summary>
    private static string RecordedListing()
    {
        return File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Afisha", "Fixtures", "ru-fashion-listing.html"))
            .Replace("  </section>", $"    <article class=\"card_card__item\"><a href=\"{new Uri(WithoutSection).AbsolutePath}\">Fixture city</a></article>\n  </section>",
                StringComparison.Ordinal);
    }
}
