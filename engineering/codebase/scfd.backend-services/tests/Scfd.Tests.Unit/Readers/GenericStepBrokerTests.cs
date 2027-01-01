using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Readers;

/// <summary>Checks that generic steps preserve fetch outcomes and never turn refusals into deletion evidence.</summary>
public sealed class GenericStepBrokerTests
{
    [Fact]
    public async Task Check_ShouldDeferSuccessfulHttpResponsesToTheContentSourceReader()
    {
        var document = CaptureReaderTests.Document("<h1>Unavailable</h1>");
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = document });
        var evidence = new LinkObservation { ExternalKey = "stable-id", SignalType = LinkSignalType.StrongNegative, Reason = "soft_404", HttpStatus = 200 };

        StepResult result = await new GenericStepBroker("fixture", "check", fetcher, [new AvailabilityReader(evidence)])
            .ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Links.Should().ContainSingle().Which.SignalType.Should().Be(LinkSignalType.StrongNegative);
        result.Links[0].Reason.Should().Be("soft_404");
        fetcher.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Check_ShouldKeepAnUnrecognizedContentSourceResponseInconclusive()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Unknown</h1>") });

        StepResult result = await new GenericStepBroker("fixture", "check", fetcher, [new AvailabilityReader(null)])
            .ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Links.Should().BeEmpty();
    }

    [Fact]
    public async Task Check_ShouldNotAttributeAnUnrelatedMissingResponseToTheKnownLink()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Gone, Document = CaptureReaderTests.Document("") with { StatusCode = 404 } });

        StepResult result = await new GenericStepBroker("fixture", "check", fetcher, [new AvailabilityReader(null)])
            .ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Links.Should().BeEmpty();
    }

    [Theory]
    [InlineData(FetchOutcomeType.Challenge)]
    [InlineData(FetchOutcomeType.Blocked)]
    [InlineData(FetchOutcomeType.RateLimited)]
    [InlineData(FetchOutcomeType.RobotsDisallowed)]
    public async Task Check_ShouldKeepRefusalOutcomesAndNeverEmitDeletion(FetchOutcomeType outcome)
    {
        var fetcher = new Fetcher(new() { OutcomeType = outcome, RetryAfter = TimeSpan.FromMinutes(3) });
        var context = new Context();
        var result = await new GenericStepBroker("generic-page", "check", fetcher, []).ExecuteAsync(Item(), context);

        result.OutcomeType.Should().Be(outcome);
        result.Links.Should().BeEmpty();
        result.RetryAfter.Should().Be(TimeSpan.FromMinutes(3));
        context.Signals.Should().ContainSingle();
        fetcher.Calls.Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Check_ShouldTellAPageThatWasNotAskedFor_FromOneThatTimedOut(bool isDeferred)
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.FetchTimeout, RetryAfter = TimeSpan.FromMinutes(3), IsDeferred = isDeferred });

        var result = await new GenericStepBroker("generic-page", "check", fetcher, []).ExecuteAsync(Item(), new Context());

        (result.OutcomeType, result.RetryAfter, result.IsDeferred).Should().Be((FetchOutcomeType.FetchTimeout, TimeSpan.FromMinutes(3), isDeferred));
    }

    [Theory]
    [InlineData(404)]
    [InlineData(410)]
    public async Task Check_ShouldEmitStrongEvidenceOnlyForDirectMissingResponses(int status)
    {
        var document = CaptureReaderTests.Document(string.Empty) with { StatusCode = status };
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Gone, Document = document });
        var result = await new GenericStepBroker("generic-page", "check", fetcher, []).ExecuteAsync(Item(), new Context());

        result.Links.Should().ContainSingle();
        result.Links[0].ExternalKey.Should().Be("stable-id");
        result.Links[0].SignalType.Should().Be(LinkSignalType.StrongNegative);
        result.Links[0].Reason.Should().Be($"direct_{status}");
    }

    [Fact]
    public async Task Enumerate_ShouldKeepOnlySameHostSitemapTargets()
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok,
            Document = CaptureReaderTests.Document("<urlset><url><loc>https://example.com/a</loc></url><url><loc>https://other.example/b</loc></url></urlset>", contentType: "application/xml"),
        });
        var result = await new GenericStepBroker("generic-site", "enumerate", fetcher, [new SitemapCaptureReader()])
            .ExecuteAsync(Item(), new Context());

        result.Next.Should().ContainSingle();
        result.Next[0].Target.Should().Be("https://example.com/a");
        result.Next[0].StepKey.Should().Be("detail");
    }

    [Fact]
    public async Task Detail_ShouldParseCached304ContentAfterAnInterruptedCapture()
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok, IsNotModified = true,
            Document = CaptureReaderTests.Document("<h1>Recovered</h1><p>Body</p>") with { StatusCode = 304 },
        });
        var result = await new GenericStepBroker("generic-page", "detail", fetcher, [new PageCaptureReader()]).ExecuteAsync(Item(), new Context());

        result.Captures.Should().ContainSingle();
        result.Captures[0].ContentProjection.Should().Contain("Recovered");
    }

    [Fact]
    public async Task Detail_ShouldMeterTransportResourceUsageRatherThanTheReplayedBodySize()
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok, IsNotModified = true, ResourceUsage = new() { Requests = 2, Bytes = 17 },
            Document = CaptureReaderTests.Document("<h1>Cached content is longer than the new bytes</h1>") with { StatusCode = 304 },
        });
        var context = new Context();
        var result = await new GenericStepBroker("generic-page", "detail", fetcher, [new PageCaptureReader()]).ExecuteAsync(Item(), context);

        result.ResourceUsage.Requests.Should().Be(2);
        result.ResourceUsage.Bytes.Should().Be(17);
        context.Signals.Single().Bytes.Should().Be(17);
        context.Signals.Single().Requests.Should().Be(2, "a run counts them when the page's reader throws");
    }

    [Fact]
    public async Task Detail_ShouldReportJavascriptShellInsteadOfCreatingAnEmptyPost()
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<div id='app'></div><script src='/app.js'></script>"),
        });
        var result = await new GenericStepBroker("generic-page", "detail", fetcher, [new PageCaptureReader()]).ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.RenderRequired);
        result.Captures.Should().BeEmpty();
    }

    private const string Prefix = "The source document could not be parsed: ";

    [Theory]
    [InlineData("https://example.com/events")]
    [InlineData("https://example.com/")]
    [InlineData("https://example.com/page?lang=ru")]
    public async Task Check_ShouldReportARedirectAwayFromTheLinkAsUnrecognized_WhenNoReaderChecksAvailability(string landed)
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Events</h1>") with { FinalUrl = new Uri(landed) } });

        StepResult result = await new GenericStepBroker("generic-page", "check", fetcher, [new PageCaptureReader()]).ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Links.Should().BeEmpty();
        result.Message!.Should().Be("The known link redirected to another page; its availability is unknown.");
    }

    [Theory]
    [InlineData("https://example.com/page")]
    [InlineData("https://example.com/page/")]
    [InlineData("http://example.com/page")]
    [InlineData("https://example.com/page?utm_source=feed&fbclid=1")]
    [InlineData("https://example.com/page#tickets")]
    public async Task Check_ShouldKeepTheLinkPresent_WhenTheLandingPageIsTheTarget(string landed)
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Show</h1>") with { FinalUrl = new Uri(landed) } });

        StepResult result = await new GenericStepBroker("generic-page", "check", fetcher, [new PageCaptureReader()]).ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Links.Should().ContainSingle().Which.SignalType.Should().Be(LinkSignalType.Present);
    }

    [Fact]
    public async Task Check_ShouldReportARedirectedNotModifiedAnswerAsUnrecognized()
    {
        var document = CaptureReaderTests.Document(string.Empty, "https://example.com/") with { RequestUrl = new Uri("https://example.com/page"), StatusCode = 304 };
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, IsNotModified = true, Document = document });

        StepResult result = await new GenericStepBroker("generic-page", "check", fetcher, []).ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Links.Should().BeEmpty();
    }

    [Fact]
    public async Task Check_ShouldKeepANotModifiedLinkPresent_WhenItAnsweredForTheTarget()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, IsNotModified = true, Document = CaptureReaderTests.Document(string.Empty) with { StatusCode = 304 } });

        StepResult result = await new GenericStepBroker("generic-page", "check", fetcher, []).ExecuteAsync(Item(), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Links.Should().ContainSingle().Which.HttpStatus.Should().Be(304);
    }

    [Fact]
    public async Task Detail_ShouldCarryTheReadersFailureMessage_IntoTheResultAndTheTrace()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Teaser</h1>") });
        var context = new Context();

        StepResult result = await new GenericStepBroker("fixture", "detail", fetcher, [new RefusingReader("Fixture says the page is a teaser.", null)])
            .ExecuteAsync(Item(stepKey: "detail"), context);

        result.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        result.Message!.Should().Be(Prefix + "Fixture says the page is a teaser.");
        context.Operations.Should().ContainSingle(operation => operation.Key == "parse-response")
            .Which.Result!.Message!.Should().Be(Prefix + "Fixture says the page is a teaser.");
    }

    [Fact]
    public async Task Detail_ShouldFlattenAndShortenALongReaderMessage()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Teaser</h1>") });
        var reader = new RefusingReader("Line one.\nLine\ttwo " + new string('x', 400), null);

        StepResult result = await new GenericStepBroker("fixture", "detail", fetcher, [reader]).ExecuteAsync(Item(stepKey: "detail"), new Context());

        result.Message!.Should().StartWith(Prefix + "Line one. Line two x").And.EndWith("…").And.HaveLength(Prefix.Length + 301);
    }

    [Fact]
    public async Task Detail_ShouldMarkTheItemGone_WhenTheReaderRefusesAPageTheContentSourceMarksRemoved()
    {
        var evidence = new LinkObservation { ExternalKey = "stable-id", SignalType = LinkSignalType.StrongNegative, Reason = "soft_404", HttpStatus = 200 };
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Removed</h1>") });

        StepResult result = await new GenericStepBroker("fixture", "detail", fetcher, [new RefusingReader("The item is unavailable.", evidence)])
            .ExecuteAsync(Item(stepKey: "detail"), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Gone);
        result.Links.Should().ContainSingle().Which.Should().Be(evidence with { ObservedAtUtc = CaptureReaderTests.Document("").FetchedAtUtc });
        result.Captures.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(LinkSignalType.Present)]
    [InlineData(LinkSignalType.WeakNegative)]
    public async Task Detail_ShouldKeepTheParseFailure_WhenAvailabilityIsInconclusive(LinkSignalType? signal)
    {
        LinkObservation? evidence = signal is { } value ? new() { ExternalKey = "stable-id", SignalType = value, Reason = "fixture", HttpStatus = 200 } : null;
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Teaser</h1>") });

        StepResult result = await new GenericStepBroker("fixture", "detail", fetcher, [new RefusingReader("Teaser only.", evidence)])
            .ExecuteAsync(Item(stepKey: "detail"), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        result.Message!.Should().Be(Prefix + "Teaser only.");
        result.Links.Should().BeEmpty();
    }

    [Fact]
    public async Task Detail_ShouldCutALongReason_WithoutSplittingASurrogatePair()
    {
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Teaser</h1>") });

        StepResult result = await new GenericStepBroker("fixture", "detail", fetcher, [new RefusingReader(new string('r', 299) + "\U0001F600 tail", null)])
            .ExecuteAsync(Item(stepKey: "detail"), new Context());

        result.Message!.Should().Be(Prefix + new string('r', 299) + "…");
    }

    [Fact]
    public async Task Enumerate_ShouldKeepAReaderRefusalAsAParseFailure()
    {
        var evidence = new LinkObservation { ExternalKey = "stable-id", SignalType = LinkSignalType.StrongNegative, Reason = "soft_404", HttpStatus = 200 };
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<h1>Catalog</h1>") });

        StepResult result = await new GenericStepBroker("fixture", "enumerate", fetcher, [new RefusingReader("Catalog markup drifted.", evidence)])
            .ExecuteAsync(Item(stepKey: "enumerate"), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        result.Links.Should().BeEmpty();
    }

    [Fact]
    public async Task Detail_ShouldMarkARemovedOlxAdGone()
    {
        const string ad = "https://www.olx.uz/d/oz/obyavlenie/desk-IDAb12.html";
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = CaptureReaderTests.Document("<html><body><h1>Объявление неактивно</h1></body></html>", ad) });

        StepResult result = await new GenericStepBroker("olx_uz_website", "detail", fetcher, [new OlxCaptureReader()]).ExecuteAsync(Item(ad, "Ab12", "detail"), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Gone);
        result.Links.Should().ContainSingle().Which.Reason.Should().Be("soft_404");
        result.Captures.Should().BeEmpty();
    }

    [Theory]
    [InlineData("enumerate")]
    [InlineData("detail")]
    public async Task Capture_ShouldReadACached304Replay_WhenTheReaderAcceptsOnly200(string step)
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok, IsNotModified = true,
            Document = CaptureReaderTests.Document("<h1>Unchanged</h1><p>Body</p>") with { StatusCode = 304 },
        });
        var context = new Context();

        StepResult result = await new GenericStepBroker("fixture", step, fetcher, [new OkOnlyReader()]).ExecuteAsync(Item(stepKey: step), context);

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Captures.Should().NotBeEmpty();
        context.Signals.Single().HttpStatus.Should().Be(304);
    }

    [Theory]
    [InlineData("1", "application/json")]
    [InlineData("1.1", "application/feed+json")]
    public async Task Detail_ShouldCapturePublisherJsonFeedThroughTheRegisteredBroker(string version, string contentType)
    {
        const string endpoint = "https://example.com/feed.json";
        var document = CaptureReaderTests.Document($$"""
            {
              "version": "https://jsonfeed.org/version/{{version}}",
              "title": "Publisher updates",
              "language": "uz",
              "author": { "name": "Publisher" },
              "items": [
                {
                  "id": 17,
                  "url": "https://example.com/posts/17?utm_source=feed",
                  "title": "Workshop",
                  "content_html": "<p>Entry is free.</p><script>ignore me</script>",
                  "date_published": "2026-12-01T10:00:00+05:00",
                  "image": "https://example.com/poster.jpg"
                },
                { "content_text": "Missing identifier" }
              ]
            }
            """, endpoint, contentType);
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, Document = document });
        using var provider = new ServiceCollection().AddSingleton<IPageFetcher>(fetcher).AddScfdReaders().BuildServiceProvider();
        using var scope = provider.CreateScope();
        var broker = scope.ServiceProvider.GetServices<IStepBroker>()
            .Single(step => step.AdapterKey == "generic-feed" && step.StepKey == "detail");

        var result = await broker.ExecuteAsync(Item(endpoint, stepKey: "detail"), new Context(ContentSourceReadMethod.Feed));

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        var capture = result.Captures.Should().ContainSingle().Which;
        capture.ExternalKey.Should().Be("17");
        capture.Url.Should().Be("https://example.com/posts/17");
        capture.Locale.Should().Be("uz");
        capture.PublishedAtUtc.Should().Be(new DateTimeOffset(2026, 12, 1, 5, 0, 0, TimeSpan.Zero));
        capture.Structured[0].GetProperty("text").GetString().Should().Be("Entry is free.");
        capture.Structured[0].GetProperty("author").GetString().Should().Be("Publisher");
        capture.Media.Should().ContainSingle().Which.Url.Should().Be("https://example.com/poster.jpg");
        fetcher.Calls.Should().Be(1);
    }

    [Fact]
    public async Task Check_ShouldLetTheContentSourceReaderJudgeACached304Replay()
    {
        var fetcher = new Fetcher(new()
        {
            OutcomeType = FetchOutcomeType.Ok, IsNotModified = true,
            Document = CaptureReaderTests.Document("<h1>Show</h1>") with { StatusCode = 304 },
        });
        var context = new Context();

        StepResult result = await new GenericStepBroker("fixture", "check", fetcher, [new OkOnlyAvailabilityReader()]).ExecuteAsync(Item(), context);

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Links.Should().ContainSingle().Which.SignalType.Should().Be(LinkSignalType.Present);
        context.Signals.Single().HttpStatus.Should().Be(304);
    }

    [Fact]
    public async Task Check_ShouldRetireARemovedOlxAdFromItsCached304Replay()
    {
        const string ad = "https://www.olx.uz/d/oz/obyavlenie/desk-IDAb12.html";
        var document = CaptureReaderTests.Document("<html><body><h1>Объявление неактивно</h1></body></html>", ad) with { StatusCode = 304 };
        var fetcher = new Fetcher(new() { OutcomeType = FetchOutcomeType.Ok, IsNotModified = true, Document = document });

        StepResult result = await new GenericStepBroker("olx_uz_website", "check", fetcher, [new OlxCaptureReader()]).ExecuteAsync(Item(ad, "Ab12"), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Links.Should().ContainSingle().Which.SignalType.Should().Be(LinkSignalType.StrongNegative);
    }

    [Theory]
    [InlineData("check", 200, true)]
    [InlineData("check", 410, true)]
    [InlineData("check", 410, false)]
    [InlineData("check", 304, false)]
    [InlineData("check", 200, false)]
    [InlineData("detail", 200, true)]
    [InlineData("detail", 200, false)]
    public async Task Execute_ShouldCarryTheTimeThePageWasRead_OnEveryObservation(
        string step,
        int status,
        bool hasAvailabilityReader)
    {
        var read = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero).AddTicks(7);
        var document = CaptureReaderTests.Document(status == 200 ? "<h1>Show</h1><p>Body</p>" : string.Empty) with { StatusCode = status, FetchedAtUtc = read };
        var fetcher = new Fetcher(new()
        {
            OutcomeType = status == 410 ? FetchOutcomeType.Gone : FetchOutcomeType.Ok, IsNotModified = status == 304, Document = document,
        });
        var evidence = new LinkObservation { ExternalKey = "stable-id", SignalType = LinkSignalType.StrongNegative, Reason = "soft_404", HttpStatus = status };
        ICaptureReader reader = hasAvailabilityReader ? new RefusingReader("The item is unavailable.", evidence) : new PageCaptureReader();

        StepResult result = await new GenericStepBroker("fixture", step, fetcher, [reader]).ExecuteAsync(Item(stepKey: step), new Context());

        result.Links.Should().ContainSingle().Which.ObservedAtUtc.Should().Be(read);
        result.Captures.Should().OnlyContain(capture => capture.CapturedAtUtc == read);
    }

    private sealed class AvailabilityReader(LinkObservation? observation) : ICaptureReader, ILinkAvailabilityReader
    {
        public string Key => "fixture";

        public bool CanRead(FetchedDocument document)
        {
            return true;
        }

        public bool CanCheck(FetchedDocument document)
        {
            return true;
        }

        public Task<WoD.Sdk.Beta.Be.Foundation.Results.Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("An availability check must not create a capture.");
        }

        public Task<LinkObservation?> ReadAvailabilityAsync(
            FetchedDocument document,
            string externalKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(observation);
        }
    }

    private sealed class RefusingReader(string reason, LinkObservation? evidence) : ICaptureReader, ILinkAvailabilityReader
    {
        public string Key => "refusing";

        public bool CanRead(FetchedDocument document)
        {
            return true;
        }

        public bool CanCheck(FetchedDocument document)
        {
            return true;
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Result<CaptureReadResult>.Fail(AppErrorFactory.Validation(reason)));
        }

        public Task<LinkObservation?> ReadAvailabilityAsync(
            FetchedDocument document,
            string externalKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult(evidence);
        }
    }

    private sealed class OkOnlyReader : ICaptureReader
    {
        private readonly PageCaptureReader _page = new();
        public string Key => "ok-only";

        public bool CanRead(FetchedDocument document)
        {
            return document.StatusCode == 200 && _page.CanRead(document);
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            return _page.ReadAsync(document, cancellationToken);
        }
    }

    private sealed class OkOnlyAvailabilityReader : ICaptureReader, ILinkAvailabilityReader
    {
        public string Key => "ok-only-check";

        public bool CanRead(FetchedDocument document)
        {
            return document.StatusCode == 200;
        }

        public bool CanCheck(FetchedDocument document)
        {
            return true;
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("An availability check must not create a capture.");
        }

        public Task<LinkObservation?> ReadAvailabilityAsync(
            FetchedDocument document,
            string externalKey,
            CancellationToken cancellationToken = default)
        {
            return Task.FromResult<LinkObservation?>(document.StatusCode == 200
                ? new LinkObservation { ExternalKey = externalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 200 } : null);
        }
    }

    private static StepItem Item(
        string target = "https://example.com/page",
        string externalKey = "stable-id",
        string stepKey = "check")
    {
        return new()
        {
            WorkItemId = Guid.NewGuid(), RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(),
            ContentSourceId = Guid.NewGuid(), StepKey = stepKey, Lane = "default", HostKey = "example.com",
            Target = target,
            Payload = JsonSerializer.SerializeToElement(new { externalKey }),
        };
    }

    private sealed class Fetcher(FetchResponse response) : IPageFetcher
    {
        public int Calls { get; private set; }
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(response);
        }
    }

    private sealed class Context(ContentSourceReadMethod readMethod = ContentSourceReadMethod.Page) : IStepContext
    {
        public List<StepSignal> Signals { get; } = [];
        public List<(string Key, StepOperationResult? Result)> Operations { get; } = [];
        public async Task<T> RunOperationAsync<T>(
            string key,
            Func<Task<T>> execute,
            Func<T, StepOperationResult>? describe = null)
        {
            T value = await execute();
            Operations.Add((key, describe?.Invoke(value)));
            return value;
        }
        public ResolvedPlan Plan { get; } = new() { StepKey = "check", Lane = "default", HostKey = "example.com", Requirements = new() };
        public ContentSourceModel ContentSource { get; } = new()
        {
        Key = "test_source", Name = "Test source", ReadMethod = readMethod, PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://example.com/"),
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(),
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "default", CapabilityPolicy = new(), Status = default,
            StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
        public HttpClient Http => throw new InvalidOperationException("The broker must use its policy-aware fetcher.");
        public IBrowserRenderer? Browser => null;
        public IChallengeDetector Challenges => throw new InvalidOperationException();
        public IUtcClock Clock => SystemUtcClock.Instance;
        public PipelineScope Scope { get; } = new();
        public PipelineLimits Limits { get; } = new();
        public int RequestsLeft => 1;

        public bool IsDestinationAllowed(Uri destination)
        {
            return true;
        }

        public Task<IContentSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default)
        {
            throw new InvalidOperationException("The broker must use its policy-aware fetcher.");
        }

        public Task<IContentSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("The broker must use its policy-aware fetcher.");
        }

        public void Observe(StepSignal signal)
        {
            Signals.Add(signal);
        }
    }
}
