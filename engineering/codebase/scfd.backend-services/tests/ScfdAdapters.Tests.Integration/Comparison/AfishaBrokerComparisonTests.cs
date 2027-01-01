using System.Net;
using AwesomeAssertions;
using ScfdAdapters.Tests.Integration.Afisha;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>States what the engine's Afisha broker and a typed one leave alike and where they differ.</summary>
/// <remarks>No production type is that typed broker; <see cref="AfishaCollectionBroker"/> stands in for it.</remarks>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class AfishaBrokerComparisonTests(AfishaReadings readings) : IClassFixture<AfishaReadings>
{
    [Fact]
    public void Requests_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Requests.Should().HaveCount(13, "robots, the listing, nine articles and two redirect hops are asked for");
        // Articles are claimed in no set order.
        readings.Typed.Requests.Should().BeEquivalentTo(readings.Engine.Requests);
        readings.Typed.Requests.Take(2).Should().Equal(readings.Engine.Requests.Take(2));
    }

    [Fact]
    public void Captures_ShouldBeTheSame_WhenArticlesAreLinkedUnderTheirSectionOrTheirDateAlone()
    {
        readings.Engine.Captures.Select(capture => capture.Split(' ')[0]).Should().HaveCount(7)
            .And.Contain([AfishaPages.Readable, AfishaPages.WithoutSection, AfishaPages.NewAddress]).And.NotContain(AfishaPages.Moved);
        readings.Typed.Captures.Should().Equal(readings.Engine.Captures);
        readings.Typed.Returned.Should().Equal(readings.Engine.Returned);
        readings.Typed.Revisions.Should().HaveCount(7).And.Equal(readings.Engine.Revisions);
    }

    [Fact]
    public void EventFields_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Fields.Should().HaveCount(7).And.OnlyContain(post => post.Contains("\"type\":\"event\"", StringComparison.Ordinal)
            && post.Contains("\"2026-12-", StringComparison.Ordinal));
        readings.Typed.Fields.Should().Equal(readings.Engine.Fields);
    }

    [Fact]
    public void ListedArticlesAndPages_ShouldBeTheSame_WhenTheTypedBrokerReadsTheSection()
    {
        readings.Engine.Listed.Should().HaveCount(9);
        readings.Typed.Listed.Should().Equal(readings.Engine.Listed);
        // Afisha's listing links no further page.
        readings.Engine.Pages.Should().ContainSingle();
        readings.Typed.Pages.Should().Equal(readings.Engine.Pages);
    }

    [Fact]
    public void Attempts_ShouldEndTheSame_ForEveryArticleButTheWithdrawnOne()
    {
        readings.Engine.Attempts.Should().HaveCount(10);
        readings.Typed.Attempts.Where(IsNotWithdrawn).Should().HaveCount(9).And.Equal(readings.Engine.Attempts.Where(IsNotWithdrawn));
    }

    [Fact]
    public void FailedReads_ShouldCountTheirRequests_OnlyWithTheEngineBroker()
    {
        readings.Engine.Runs[1].Should().Be("post_follow_up_capture partial detail_failures captured=7 unchanged=0 failed=1 requests=11");
        // The gone article's request and the withdrawn one's two reach no budget.
        readings.Typed.Runs[1].Should().Be("post_follow_up_capture partial detail_failures captured=7 unchanged=0 failed=1 requests=8");
        readings.Typed.Runs[0].Should().Be(readings.Engine.Runs[0]);
    }

    [Fact]
    public void Traces_ShouldHoldTheListingsStatusAndTheStepsParts_OnlyWithTheEngineBroker()
    {
        readings.Engine.TraceOf(AfishaPages.Listing).Should().Be("200 operations fetch,parse-response,paginate,save-discoveries");
        readings.Typed.TraceOf(AfishaPages.Listing).Should().Be("no status operations enumerate,save-discoveries");
        readings.Engine.TraceOf(AfishaPages.Readable).Should().Be("200 operations fetch,parse-response,normalize-capture,save-capture");
        readings.Typed.TraceOf(AfishaPages.Readable).Should().Be("200 operations detail,normalize-capture,save-capture");
    }

    [Fact]
    public void WithdrawnArticle_ShouldFailUnderAnotherOutcome_WhenTheTypedBrokerReadsIt()
    {
        readings.Engine.Attempts.Should().ContainSingle(attempt => !IsNotWithdrawn(attempt))
            .Which.Should().EndWith("failed attempt 1 unexpected_content The listing did not yield a capture.");
        readings.Typed.Attempts.Should().ContainSingle(attempt => !IsNotWithdrawn(attempt))
            .Which.Should().EndWith("failed attempt 1 unrecognized The page holds no ad the reader recognized.");
    }

    [Fact]
    public async Task WithdrawnArticle_ShouldPassAsRead_WhenTheEngineBrokerMeetsItInACaptureRun()
    {
        static RecordedOrigin Origin()
        {
            return AfishaPages.Origin().Page(AfishaPages.Listing, AfishaSection.ListingPage(AfishaPages.Withdrawn));
        }

        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Afisha, Origin, async section =>
        {
            await section.RunAsync(WorkType.Capture);

            return (await section.Host.RunsAsync()).Single();
        });

        // The section page it lands on is readable, so the engine's step ends well with no capture.
        engine.Should().Be("capture completed exhausted captured=0 unchanged=0 failed=0 requests=4");
        typed.Should().Be("capture failed detail_failures captured=0 unchanged=0 failed=1 requests=2");
    }

    [Fact]
    public async Task GoneArticle_ShouldTurnItsStoredLinkSuspect_OnlyWithTheEngineBroker()
    {
        static RecordedOrigin Origin()
        {
            return AfishaPages.Origin().Page(AfishaPages.Listing, AfishaSection.ListingPage(AfishaPages.Readable));
        }

        var (engine, typed) = await ComparedSection.PlayAsync(BrokerPair.Afisha, Origin, async section =>
        {
            await section.CollectAsync();
            section.Origin.Fail(AfishaPages.Readable, HttpStatusCode.NotFound, null);
            section.Host.Clock.Advance(TimeSpan.FromHours(7));
            await section.RunAsync(WorkType.Refresh);

            return (await section.LinesAsync("SELECT external_key || ' ' || status AS line FROM scfd.post_links")).Single();
        });

        engine.Should().Be(AfishaPages.Readable + " suspect");
        typed.Should().Be(AfishaPages.Readable + " live");
    }

    [Fact]
    public async Task HomePage_ShouldLeadToEverySection_OnlyWithTheEngineBroker()
    {
        const string home = "https://www.afisha.uz/ru";
        string page = AfishaSection.ListingPage(AfishaPages.Readable);
        await using var section = await ComparedSection.StartAsync(BrokerPair.Afisha, isTyped: false, AfishaPages.Origin().Page(home, page));
        var planned = await section.Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(section.PipelineId));
        var pipeline = await section.Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = planned.ContentSourceId, Scope = new() { Url = home },
        }));
        await section.Host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(pipeline.Id));
        await section.Host.WorkAsync();
        await using var alone = BrokerPair.Afisha.BuildAlone(AfishaPages.Origin().Page(home, page));

        var read = await BrokerPair.Afisha.Broker(alone).GetAllAsync(new SourceGetAllRequest { Url = new Uri(home) });

        section.Steps.Should().ContainSingle().Which.Result.Next.Where(target => target.StepKey == "enumerate").Select(target => target.Target)
            .Should().Equal(home + "/fashion", home + "/concerts", home + "/exhibitions");
        // The package walks one next page at a time and takes the first link to a listing for it.
        read.Should().BeOfType<Result<SourceCollectionPage>.Success>().Which.Value.Next.Should().Be("0|" + home + "/fashion");
    }

    private static bool IsNotWithdrawn(string attempt)
    {
        return !attempt.Contains(AfishaPages.Withdrawn, StringComparison.Ordinal);
    }
}
