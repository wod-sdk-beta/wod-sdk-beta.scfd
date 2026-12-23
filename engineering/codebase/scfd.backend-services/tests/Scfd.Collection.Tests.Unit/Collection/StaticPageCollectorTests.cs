using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Scfd.Collection.Tests.Unit.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace Scfd.Collection.Tests.Unit.Collection;

public sealed class StaticPageCollectorTests
{
    [Fact]
    public async Task Collect_ShouldKeepARemovedAdGone_WhenItsSecondReadIsNotModified()
    {
        var host = new FetchTestHost();
        var removed = FetchTestHost.Response(body: "<div data-testid='ad-inactive'></div>");
        removed.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        host.Transport.Responses.Enqueue(removed);
        host.Transport.Responses.Enqueue(FetchTestHost.Response(HttpStatusCode.NotModified, string.Empty));
        var collector = new StaticPageCollector(host.Fetcher);
        var request = new PageCollectionRequest
        {
            Url = new Uri("https://www.olx.uz/d/obyavlenie/desk-IDAb12.html"), Readers = [new OlxCaptureReader()], ExternalKey = "Ab12",
            RobotsPolicyType = RobotsPolicyType.Ignore,
        };

        var first = await collector.CollectAsync(request);
        var second = await collector.CollectAsync(request);

        host.Transport.Requests[1].Headers["If-None-Match"].Should().Be("\"v1\"");
        first.OutcomeType.Should().Be(FetchOutcomeType.Gone);
        second.OutcomeType.Should().Be(FetchOutcomeType.Gone);
        second.Link!.Reason.Should().Be("soft_404");
    }
}
