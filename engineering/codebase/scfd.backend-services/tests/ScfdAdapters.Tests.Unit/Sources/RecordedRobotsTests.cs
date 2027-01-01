using System.Net;
using System.Text;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Unit.Sources;

/// <summary>Fetches every address of the collected sources under the <c>robots.txt</c> each site served.</summary>
public sealed class RecordedRobotsTests
{
    private const string OlxHost = "www.olx.uz";
    private const string AfishaHost = "www.afisha.uz";
    private const string Ad = "https://www.olx.uz/d/obyavlenie/kvartira-IDAb12.html";

    // The rule lines of each file, read 2026-12-23.
    private static readonly Dictionary<string, string> Robots = new(StringComparer.Ordinal)
    {
        [OlxHost] = """
            User-agent: *
            Disallow: */ajax/
            Disallow: */adminpanel/
            Disallow: */facebook/
            Disallow: */rss/
            Disallow: */account/
            Disallow: */myaccount/
            Disallow: */print/
            Disallow: */chat/
            Disallow: */i2/obyavlenie/abuse/
            Disallow: */m/obyavlenie/abuse/
            Disallow: */advertising/
            Disallow: */obyavlenie/flyer/
            Disallow: */obyavlenie/contact/
            Disallow: */payment/
            Disallow: */post-new-ad
            Disallow: */favorites
            Disallow: */abuse/
            Disallow: */search/
            Disallow: */searchform/
            Disallow: */observed
            Disallow: */adding
            Disallow: */list/next/
            Disallow: */list/prev/
            Disallow: */api/v1/users/me/
            Disallow: */api/v1/offers/*/page-views/
            Disallow: */api/v1/offers/*/suggested/
            Disallow: */api/v1/targeting/
            Disallow: */api/v1/offers/metadata/
            Disallow: */i2/obyavlenie/contact/*
            Disallow: /api/open/oauth/token/
            Disallow: */i2/*
            Disallow: /*?*search%5B
            Disallow: /*?*search[
            Disallow: /*?*reason=
            Disallow: /*?*ad_reason
            Allow: /
            """,
        [AfishaHost] = """
            User-agent: *
            Disallow: /adm/
            Disallow: /api/
            Disallow: /ru/search
            Disallow: /uz/search
            """,
    };

    [Fact]
    public async Task Fetch_ShouldReachEveryDeclaredAddress_AndWhatTheOlxReaderFindsThere()
    {
        var site = new RecordedSite();
        await using var provider = Provider(site);
        var fetcher = provider.GetRequiredService<IPageFetcher>();
        var reader = new OlxCaptureReader();
        string[] declared = [.. Declared().Distinct(StringComparer.Ordinal)];
        var due = new Queue<string>(declared);
        var asked = new HashSet<string>(StringComparer.Ordinal);
        var refused = new List<string>();

        while (due.TryDequeue(out var address))
        {
            if (!asked.Add(address))
                continue;

            var response = await fetcher.FetchAsync(new FetchRequest { Uri = new Uri(address) });
            if (response.OutcomeType != FetchOutcomeType.Ok)
                refused.Add($"{response.OutcomeType} {address}");
            // The next page and the ads, whose address a check asks for again.
            else if (address != Ad && response.Document is { } page && reader.CanRead(page))
                foreach (var found in (await reader.ReadAsync(page)).Should().BeOfType<Result<CaptureReadResult>.Success>().Subject.Value.Discovered)
                    due.Enqueue(found.Url);
        }

        refused.Should().BeEmpty();
        declared.Select(address => new Uri(address).IdnHost).Distinct().Should().BeEquivalentTo(Robots.Keys, "the test covers both sources");
        asked.Should().Contain(Ad).And.Contain(OlxPipelinePlan.Declaration.Targets.Select(target => target.Url + "?page=2"));
        site.Pages.Should().BeEquivalentTo(asked, "every address passed the site's own rules");
    }

    /// <summary>The broker builds its routes itself, and from the same category and region they are the plan's.</summary>
    [Fact]
    public async Task OlxBroker_ShouldReachTheAddressOfEveryTargetsCategory()
    {
        var site = new RecordedSite();
        await using var provider = Provider(site);
        var olx = provider.GetRequiredService<ISourceCollectionBroker<OlxGetAllRequest>>();

        foreach (var selection in OlxPipelinePlan.Declaration.Targets.Select(target => target.Selection))
            (await olx.GetAllAsync(new OlxGetAllRequest
            {
                ExternalCategory = EnumSnakeCaseNames<OlxExternalCategoryType>.Members[selection.ExternalCategoryKey!], Region = selection.Region,
            })).Should().BeOfType<Result<SourceCollectionPage>.Success>(selection.ExternalCategoryKey);

        site.Pages.Should().Equal(OlxPipelinePlan.Declaration.Targets.Select(target => target.Url));
    }

    /// <summary>The recorded rules refuse the address the sections had and any other filter.</summary>
    [Theory]
    [InlineData("?search%5Border%5D=created_at%3Adesc")]
    [InlineData("?search[order]=created_at:desc&page=2")]
    [InlineData("?reason=ad_not_active")]
    public async Task Fetch_ShouldRefuseAFilteredOlxAddress(string query)
    {
        var site = new RecordedSite();
        await using var provider = Provider(site);

        var response = await provider.GetRequiredService<IPageFetcher>().FetchAsync(new FetchRequest { Uri = new Uri(OlxSourceAdapter.ApartmentRentCatalog + query) });

        response.OutcomeType.Should().Be(FetchOutcomeType.RobotsDisallowed);
        site.Pages.Should().BeEmpty();
    }

    /// <summary>Lists the plans' targets, the adapters' sections, and the setups' searches of the two sites.</summary>
    private static IEnumerable<string> Declared()
    {
        PipelinePlanDeclaration[] plans = [OlxPipelinePlan.Declaration, AfishaPipelinePlan.Declaration];

        return plans.SelectMany(plan => plan.Targets).Select(target => target.Url)
            .Concat(new OlxSourceAdapter().Sections(ContentSource(OlxHost)).Select(section => section.Url))
            .Concat(new AfishaSourceAdapter().Sections(ContentSource(AfishaHost)).Select(section => section.Url))
            .Concat(MarketplaceProfiles.All.SelectMany(profile => profile.Searches).Select(search => search.Url)
                .Concat(OcharoContentSourceRegistry.Current.RegisteredRoutes(includeInstagram: false).Select(route => route.Channel.PipelineUrl))
                .Where(url => Robots.ContainsKey(new Uri(url).IdnHost)));
    }

    private static ServiceProvider Provider(RecordedSite site)
    {
        // A step longer than the pace, so the next request is always due by the time the fetcher looks at the clock.
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero)) { AutoAdvanceAmount = TimeSpan.FromSeconds(3) };
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock).AddSingleton<IFetchTransportFactory>(site);
        services.AddSourceCollection(options => options.Timeout = TimeSpan.FromMinutes(10)).AddOlxSourceCollectionBroker();

        return services.BuildServiceProvider();
    }

    private static ContentSourceModel ContentSource(string host)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.CreateVersion7(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri($"https://{host}/"), ReadMethod = ContentSourceReadMethod.Page, RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(), Status = ContentSourceStatus.Active,
            StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }

    /// <summary>Serves the recorded files, and one results page that links an ad and the page after it.</summary>
    private sealed class RecordedSite : HttpMessageHandler, IFetchTransportFactory
    {
        /// <summary>Gets the addresses asked for besides <c>robots.txt</c>, in order.</summary>
        internal List<string> Pages { get; } = [];

        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Route(new HttpClient(this, disposeHandler: false), destination.IdnHost));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var uri = request.RequestUri!;
            bool isRobots = uri.AbsolutePath == "/robots.txt";
            if (!isRobots)
                Pages.Add(uri.AbsoluteUri);
            string next = uri.Query.Length == 0 ? "<a data-testid='pagination-forward' href='?page=2'>Next</a>" : string.Empty;
            string body = isRobots ? Robots[uri.IdnHost]
                : $"<div data-testid='listing-grid'><a href='{Ad}?reason=promoted'>Flat</a></div>{next}";

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, isRobots ? "text/plain" : "text/html"),
            });
        }
    }

    private sealed class Route(HttpClient client, string host) : IFetchTransportLease
    {
        public HttpClient Client => client;
        public CookieContainer? Cookies => null;
        public bool IsPrivate => false;
        public string RouteKey => "test-route";

        public bool IsAllowed(Uri destination)
        {
            return destination.IdnHost == host;
        }

        public ValueTask DisposeAsync()
        {
            client.Dispose();

            return ValueTask.CompletedTask;
        }
    }
}
