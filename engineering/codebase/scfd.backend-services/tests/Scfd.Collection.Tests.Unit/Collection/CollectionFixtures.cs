using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Scfd.Collection.Tests.Unit.Fetching;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;

namespace Scfd.Collection.Tests.Unit.Collection;

/// <summary>Reads <c>item URL [title]</c>, <c>next URL</c>, <c>ad KEY</c>, <c>shell</c> and refusal lines.</summary>
internal sealed class LineReader : ICaptureReader
{
    public string Key => "test-lines";

    public bool CanRead(FetchedDocument document)
    {
        return document.ContentType == "text/html";
    }

    public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
    {
        var discovered = new List<DiscoveredUrl>();
        var captures = new List<Capture>();
        foreach (var line in Encoding.UTF8.GetString(document.Body.Span).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(' ', 3);
            switch (parts[0])
            {
                case "item": discovered.Add(new DiscoveredUrl { Url = parts[1], ExternalKey = parts[1][(parts[1].LastIndexOf('/') + 1)..], Title = parts.ElementAtOrDefault(2) }); break;
                case "next": discovered.Add(new DiscoveredUrl { Url = parts[1], IsListing = true }); break;
                case "ad": captures.Add(Capture(document, parts[1], [])); break;
                case "shell": captures.Add(Capture(document, "shell", ["render_required"])); break;
                case "bad": return Task.FromResult(Result<CaptureReadResult>.Fail(AppErrorFactory.Validation("bad page")));
                // A reason whose 300th character opens a surrogate pair.
                case "long": return Task.FromResult(Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(new string('r', 299) + "\U0001F600 and more")));
            }
        }

        return Task.FromResult(Result<CaptureReadResult>.Ok(new CaptureReadResult { Discovered = discovered, Captures = captures }));
    }

    private static Capture Capture(
        FetchedDocument document,
        string key,
        IReadOnlyList<string> warnings)
    {
        return new()
        {
            ExternalKey = key, Url = document.FinalUrl.AbsoluteUri, RequestUrl = document.RequestUrl.AbsoluteUri,
            FinalUrl = document.FinalUrl.AbsoluteUri, CapturedAtUtc = document.FetchedAtUtc, Body = document.Body,
            ContentProjection = key, Warnings = warnings,
        };
    }
}

/// <summary>The test registry's own categories: two live ones, one retired by a successor and one dropped.</summary>
public enum TestExternalCategoryType
{
    [EnumRoute("/a/")]
    Flats,

    [EnumRoute("/b/")]
    Rooms,

    [EnumRoute("/studios/")]
    [RetiredBy(TestExternalCategoryType.Rooms)]
    Studios,

    [EnumRoute("/lofts/")]
    [Retired]
    Lofts,
}

/// <summary>The test registry's internal categories.</summary>
public enum TestInternalCategoryType
{
    [MapsFrom(TestExternalCategoryType.Flats, TestExternalCategoryType.Rooms, TestExternalCategoryType.Studios)]
    Housing,

    [MapsFrom(TestExternalCategoryType.Lofts)]
    Lofts,
}

internal sealed record TestCategoryRequest : SourceGetAllRequest<TestExternalCategoryType, TestInternalCategoryType>;

internal static class TestRegistry
{
    internal const string Key = "test_registry";
    internal const string Origin = "https://www.test.uz";
    internal static readonly Uri Catalog = new("https://www.test.uz/catalog");
    internal static readonly Uri RouteA = new("https://www.test.uz/a/");
    internal static readonly Uri RouteB = new("https://www.test.uz/b/");
    internal static readonly IReadOnlyCollection<string> Hosts = ["www.test.uz", "test.uz"];

    internal static Uri Ad(string id)
    {
        return new($"https://www.test.uz/ad/{id}");
    }

    internal static Result<IReadOnlyList<Uri>> Routes(Result<IReadOnlyList<string>> resolved)
    {
        return resolved is Result<IReadOnlyList<string>>.Failure failure
            ? Result<IReadOnlyList<Uri>>.Fail(failure.Error)
            : Result<IReadOnlyList<Uri>>.Ok(((Result<IReadOnlyList<string>>.Success)resolved).Value.Select(route => new Uri(Origin + route)).ToArray());
    }

    internal static Result<Uri>? Url(SourceGetByIdRequest request)
    {
        return request.Id is { } id ? Result<Uri>.Ok(Ad(id)) : null;
    }
}

internal sealed class TestStaticBroker(StaticPageCollector collector) : StaticSourceCollectionBroker(collector)
{
    public override string SourceKey => TestRegistry.Key;

    protected override IReadOnlyList<ICaptureReader> Readers { get; } = [new LineReader()];

    protected override IReadOnlyCollection<string> Hosts => TestRegistry.Hosts;

    protected override Result<IReadOnlyList<Uri>> RoutesFor(SourceGetAllRequest request)
    {
        return request.HasCategory ? TestRegistry.Routes(CategoryRoutes<TestExternalCategoryType, TestInternalCategoryType>(request)) : base.RoutesFor(request);
    }

    protected override Result<Uri> UrlForId(SourceGetByIdRequest request)
    {
        return TestRegistry.Url(request) ?? base.UrlForId(request);
    }
}

internal sealed class TestRenderedBroker(RenderedPageCollector collector) : BrowserRenderedSourceCollectionBroker(collector)
{
    public override string SourceKey => TestRegistry.Key;

    protected override IReadOnlyList<ICaptureReader> Readers { get; } = [new LineReader()];

    protected override IReadOnlyCollection<string> Hosts => TestRegistry.Hosts;

    protected override Result<Uri> UrlForId(SourceGetByIdRequest request)
    {
        return TestRegistry.Url(request) ?? base.UrlForId(request);
    }
}

/// <summary>The real host gate over scripted <c>robots.txt</c> replies and an in-memory host state.</summary>
internal sealed class GateHost
{
    internal readonly FetchTestHost.TestClock Clock = new();
    internal readonly FetchTestHost.MemoryHosts Hosts = new();
    internal readonly FetchTestHost.ScriptedTransport Transport = new();
    internal string Robots { get; set; } = "User-agent: *\nAllow: /";

    internal GateHost()
    {
        Transport.SendOverride = (request, _) => request.RequestUri!.AbsolutePath == "/robots.txt"
            ? Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Robots, Encoding.UTF8, "text/plain") })
            : throw new InvalidOperationException($"The gate sent the page {request.RequestUri} over the network.");
    }

    internal IFetchHostGate Gate => new FetchHostGate(new Routes(Transport), Hosts, Options.Create(new SourceFetchOptions { MinimumDelay = TimeSpan.Zero }),
        new GenericChallengeDetector(new UtcClock(Clock)), new UtcClock(Clock), Clock, new RouteRobotsCache());

    internal int PageRequests => Transport.Requests.Count(request => request.Uri.AbsolutePath != "/robots.txt");

    private sealed class Routes(HttpMessageHandler handler) : IFetchTransportFactory
    {
        public ValueTask<IFetchTransportLease> AcquireAsync(
            Uri destination,
            CookieContainer? runCookies = null,
            CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IFetchTransportLease>(new Lease(new HttpClient(handler, disposeHandler: false), destination));
        }

        private sealed class Lease(HttpClient client, Uri origin) : IFetchTransportLease
        {
            public HttpClient Client => client;
            public CookieContainer? Cookies => null;
            public bool IsPrivate => false;
            public string RouteKey => "test";

            public bool IsAllowed(Uri destination)
            {
                return destination.IdnHost == origin.IdnHost;
            }

            public ValueTask DisposeAsync()
            {
                client.Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
