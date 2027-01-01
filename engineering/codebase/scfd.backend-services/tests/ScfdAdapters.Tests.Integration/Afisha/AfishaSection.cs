using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Integration.Afisha;

/// <summary>Represents one of Ocharo's Afisha sections, on a fresh host over a fake origin.</summary>
internal sealed class AfishaSection : CollectedSection
{
    /// <summary>Holds the listing of the fashion section.</summary>
    internal const string Fashion = "https://www.afisha.uz/ru/fashion";

    private const string Exhibitions = "https://www.afisha.uz/ru/exhibitions";

    private readonly OcharoSetup _setup;

    private AfishaSection(
        SetupHost host,
        FakeOrigin origin,
        OcharoSetup setup,
        OcharoContentSourceRegistration route)
        : base(host, origin, route.PipelineId, route.SubscriptionId)
    {
        _setup = setup;
        Listing = route.Seed;
    }

    /// <inheritdoc />
    internal override string Listing { get; }

    /// <inheritdoc />
    internal override CollectedSection Neighbour => new AfishaSection(Host, Origin, _setup, Route(_setup, Exhibitions));

    /// <summary>Boots a host with the event sources and returns the fashion section of Ocharo's setup.</summary>
    internal static async Task<AfishaSection> StartAsync()
    {
        var clock = SetupHost.NewClock();
        var origin = new FakeOrigin(clock);
        var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
        {
            services.AddOcharoEventContentSources();
            services.AddSingleton<IPageFetcher>(origin);
        });
        var setup = await host.ValueAsync<OcharoContentSourceProvisioner, OcharoSetup>(provisioner => provisioner.EnsureAsync());

        return new(host, origin, setup, Route(setup, Fashion));
    }

    /// <inheritdoc />
    internal override string ServeItem()
    {
        string article = Listing == Fashion ? "2026/11/14/runway-week-closing" : "2026/11/13/designer-show", url = Listing + "/" + article;
        Origin.Serve(Listing, ListingPage(url));
        Origin.Serve(url, ArticlePage(article));

        return url;
    }

    /// <summary>Builds the link of an article of the fashion section.</summary>
    /// <param name="article">The article's date and name, such as <c>2026/11/14/runway-week-closing</c>.</param>
    internal static string ArticleUrl(string article)
    {
        return Fashion + "/" + article;
    }

    /// <summary>Builds a listing page: the site's navigation and the given links.</summary>
    /// <param name="links">The links, as the page writes them.</param>
    internal static string ListingPage(params string[] links)
    {
        return "<html lang='ru'><nav><a href='/ru/fashion'>Мода</a><a href='/ru/concerts'>Концерты</a><a href='/ru/exhibitions'>Выставки</a></nav><main>"
            + string.Concat(links.Select(url => $"<article><a href='{url}'>Event</a></article>")) + "</main></html>";
    }

    /// <summary>Builds an article page whose event starts on the usual day.</summary>
    /// <param name="article">The article's date and name.</param>
    internal static string ArticlePage(string article)
    {
        return ArticlePage(article, StartsOn(article));
    }

    /// <summary>Builds an article page with a title, an image, a text and the event Afisha embeds.</summary>
    /// <param name="article">The article's date and name.</param>
    /// <param name="startsOn">The event's first day.</param>
    internal static string ArticlePage(string article, string startsOn)
    {
        string slug = article.Split('/')[^1], name = "Fixture " + slug.Replace('-', ' ');

        return $"<html lang='ru'><article><h1>{name}</h1><img src='/uploads/{slug}.jpg' alt=''><p>A fashion event for designers.</p></article>"
            + "<script type='application/ld+json'>" + JsonSerializer.Serialize(new Dictionary<string, object>
            {
                ["@type"] = "Event", ["name"] = name, ["startDate"] = startsOn + "T17:00:00+05:00",
            }) + "</script></html>";
    }

    /// <summary>Gets the usual day of an article's event: the December day its link names in November.</summary>
    /// <param name="article">The article's date and name.</param>
    internal static string StartsOn(string article)
    {
        return "2026-12-" + article.Split('/')[2];
    }

    private static OcharoContentSourceRegistration Route(OcharoSetup setup, string listing)
    {
        return setup.ContentSources.Single(item => item.Seed == listing);
    }
}
