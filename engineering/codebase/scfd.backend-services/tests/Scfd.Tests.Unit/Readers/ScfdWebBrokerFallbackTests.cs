using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace Scfd.Tests.Unit.Readers;

/// <summary>A named source's broker uses its own reader; a challenge-detecting reader joins the chain.</summary>
public sealed class ScfdWebBrokerFallbackTests
{
    private const string Event = "https://named.example/events/1";

    [Fact]
    public async Task Detail_ShouldBeUnrecognized_WhenTheNamedReaderCannotReadThePage()
    {
        // The generic page reader would read this news page; the named broker must not hand it over.
        StepResult result = await RunDetailAsync<NamedReader>(Document("<html><body><h1>News</h1><p>Unrelated story.</p></body></html>",
            "https://named.example/news/1"));

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Captures.Should().BeEmpty();
    }

    [Fact]
    public async Task Detail_ShouldCaptureWithTheNamedReader_WhenItCanReadThePage()
    {
        StepResult result = await RunDetailAsync<NamedReader>(Document("<html><body><h1>Fair</h1></body></html>", Event));

        result.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        result.Captures.Should().ContainSingle().Which.ExternalKey.Should().Be("named-1");
    }

    [Fact]
    public void AddScfdWebBroker_ShouldJoinAReaderThatDetectsChallengesToTheChallengeChain()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection();
        services.AddScfdWebBroker<NamedAdapter, DetectingReader>(new ContentSourceKey("named_website"));
        using var provider = services.BuildServiceProvider();

        ChallengeVerdict? verdict = provider.GetRequiredService<IChallengeDetector>().Detect(Probe("<html><head><title>Access denied</title></head></html>"));

        verdict!.OutcomeType.Should().Be(FetchOutcomeType.Challenge);
        verdict.DetectorKey.Should().Be("named");
    }

    [Fact]
    public void AddScfdWebBroker_ShouldLeaveTheChainToTheGenericDetector_WhenTheReaderDetectsNothing()
    {
        var services = new ServiceCollection();
        services.AddSourceCollection();
        services.AddScfdWebBroker<NamedAdapter, NamedReader>(new ContentSourceKey("named_website"));
        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<IChallengeDetector>().Detect(Probe("<html><head><title>Access denied</title></head></html>")).Should().BeNull();
    }

    private static async Task<StepResult> RunDetailAsync<TReader>(FetchedDocument document) where TReader : class, ICaptureReader
    {
        var services = new ServiceCollection();
        services.AddSingleton<IPageFetcher>(new Fetcher(document));
        services.AddScfdReaders();
        services.AddScfdWebBroker<NamedAdapter, TReader>(new ContentSourceKey("named_website"));
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        IStepBroker broker = scope.ServiceProvider.GetServices<IStepBroker>().Single(step => step.AdapterKey == "named" && step.StepKey == "detail");

        return await broker.ExecuteAsync(Item(), new Context());
    }

    private static FetchedDocument Document(string html, string finalUrl)
    {
        return new()
        {
            RequestUrl = new Uri(Event), FinalUrl = new Uri(finalUrl), StatusCode = 200, ContentType = "text/html",
            Body = Encoding.UTF8.GetBytes(html),
            FetchedAtUtc = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero),
        };
    }

    private static ChallengeProbe Probe(string body)
    {
        return new()
        {
            RequestUri = new Uri(Event), FinalUri = new Uri(Event), StatusCode = 200, ContentType = "text/html", Body = body,
        };
    }

    private static StepItem Item()
    {
        return new()
        {
            WorkItemId = Guid.NewGuid(), RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), 
            ContentSourceId = Guid.NewGuid(), StepKey = "detail", Lane = "default", HostKey = "named.example", Target = Event,
            Payload = JsonSerializer.SerializeToElement(new { externalKey = "named-1" }),
        };
    }

    private sealed class NamedAdapter : ISourceAdapter
    {
        public string Key => "named";

            public bool CanServe(ContentSourceModel source)
            {
                return false;
            }

        public AdapterDescriptor Describe(ContentSourceModel source)
        {
            throw new NotSupportedException("The test never describes the adapter.");
        }
    }

    private class NamedReader : ICaptureReader
    {
        public string Key => "named";

        public bool CanRead(FetchedDocument document)
        {
            return document.FinalUrl.AbsolutePath.StartsWith("/events/", StringComparison.Ordinal);
        }

        public Task<Result<CaptureReadResult>> ReadAsync(FetchedDocument document, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Result<CaptureReadResult>.Ok(new CaptureReadResult
            {
                Captures =
                [
                    new Capture
                    {
                        ExternalKey = "named-1", Url = document.FinalUrl.AbsoluteUri, RequestUrl = document.RequestUrl.AbsoluteUri,
                        FinalUrl = document.FinalUrl.AbsoluteUri, CapturedAtUtc = document.FetchedAtUtc, Body = document.Body,
                        ContentProjection = "named-1",
                    },
                ],
            }));
        }
    }

    private sealed class DetectingReader : NamedReader, IChallengeDetector
    {
        public ChallengeVerdict? Detect(ChallengeProbe probe)
        {
            return probe.FinalUri.IdnHost == "named.example" && probe.Body.Contains("<title>Access denied</title>", StringComparison.Ordinal)
                ? new() { OutcomeType = FetchOutcomeType.Challenge, Type = ChallengeType.CaptchaOther, DetectorKey = Key, Evidence = "named_title" }
                : null;
        }
    }

    private sealed class Fetcher(FetchedDocument document) : IPageFetcher
    {
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new FetchResponse { OutcomeType = FetchOutcomeType.Ok, Document = document });
        }
    }

    private sealed class Context : IStepContext
    {
        public ResolvedPlan Plan { get; } = new() { StepKey = "detail", Lane = "default", HostKey = "named.example", Requirements = new() };
        public ContentSourceModel ContentSource { get; } = new()
        {
        Name = "Test source",
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri("https://named.example/"), ReadMethod = ContentSourceReadMethod.Page,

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

        public Task<T> RunOperationAsync<T>(
            string key,
            Func<Task<T>> execute,
            Func<T, StepOperationResult>? describe = null)
        {
            return execute();
        }

        public void Observe(StepSignal signal) { }
    }
}
