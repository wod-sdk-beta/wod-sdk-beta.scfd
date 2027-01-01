using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Unit.Instagram;

public sealed class InstagramStepTests
{
    [Fact]
    public async Task ExecuteAsync_ShouldStopAtThePostLimit_WhenPaginationContinues()
    {
        var client = new FixtureClient();
        var broker = new InstagramStepBroker(client);
        var context = new Context();
        var first = await broker.ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        first.Captures.Should().ContainSingle();
        first.Next.Should().ContainSingle();
        first.Next.Single().Target.Should().StartWith("https://www.instagram.com/teplofest/?__harvest_cursor=");
        first.Next.Single().Target.Should().NotContain("opaque-cursor");
        var continuation = first.Next.Single();
        var last = await broker.ExecuteAsync(Item(continuation.Target) with { Payload = continuation.Payload }, context);

        last.Next.Should().BeEmpty();
        last.Message!.Should().Contain("post limit");
        last.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        client.Calls.Should().Equal(("teplofest", 2, (string?)null), ("teplofest", 1, "opaque-cursor"));
        context.Signals.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(70)]
    [InlineData(100)]
    public async Task ExecuteAsync_ShouldShrinkLastRequest_WhenBudgetCountsMalformedAndRepeatedRecords(int maximum)
    {
        var client = new FixtureClient { ShouldFillRequestedPage = true, ShouldIncludeMalformed = true };
        var context = new Context { Limits = new() { MaxItems = maximum, MaxPages = 1, PageSize = 1 } };
        var broker = new InstagramStepBroker(client);

        var first = await broker.ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);
        var next = first.Next.Should().ContainSingle().Subject;
        next.Payload!.Value.GetProperty("scanned").GetInt32().Should().Be(50);
        first.Captures.Should().HaveCount(49);

        var last = await broker.ExecuteAsync(Item(next.Target) with { Payload = next.Payload }, context);

        client.Calls.Select(call => call.Item2).Should().Equal(50, maximum - 50);
        last.Captures.Should().HaveCount(maximum - 51);
        last.Next.Should().BeEmpty();
        last.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReportThePostLimit_WhenEveryRecordIsMalformed()
    {
        var client = new FixtureClient { ShouldFillRequestedPage = true, ShouldIncludeMalformed = true };
        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { Limits = new() { MaxItems = 1 } });

        result.OutcomeType.Should().Be(FetchOutcomeType.Unrecognized);
        result.Captures.Should().BeEmpty();
        result.Next.Should().BeEmpty();
        result.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        client.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldStopAtTheSafetyLimit_WhenShortPagesAreExcessive()
    {
        var client = new FixtureClient();
        var item = Item("https://www.instagram.com/teplofest/?__harvest_cursor=opaque") with
        {
            Payload = JsonSerializer.SerializeToElement(new { after = "opaque-cursor", page = 99, scanned = 99, recognized = 99 }),
        };

        var result = await new InstagramStepBroker(client).ExecuteAsync(item, new Context { Limits = new() { MaxItems = 2000 } });

        result.Next.Should().BeEmpty();
        result.CompletionReasonType.Should().Be(RunReasonType.PageLimit);
        result.Message!.Should().Contain("safety limit");
    }

    [Fact]
    public async Task ExecuteAsync_ShouldContinueWithRemainingPostBudget_WhenPageIsMalformed()
    {
        var client = new FixtureClient { ShouldIncludeMalformed = true, IsMalformedOnlyOnFirstPage = true };
        var broker = new InstagramStepBroker(client);
        var context = new Context { Limits = new() { MaxItems = 2 } };

        var first = await broker.ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        first.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        first.Captures.Should().BeEmpty();
        first.Message!.Should().Contain("malformed");
        var next = first.Next.Should().ContainSingle().Subject;
        var last = await broker.ExecuteAsync(Item(next.Target) with { Payload = next.Payload }, context);

        last.Captures.Should().ContainSingle();
        last.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        last.Next.Should().BeEmpty();
        client.Calls.Select(call => call.Item2).Should().Equal(2, 1);
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReportThePostLimit_WhenOversizedLastResponseDiscardsRecords()
    {
        var client = new FixtureClient { RecordCount = 3, HasNoCursor = true };
        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { Limits = new() { MaxItems = 2 } });

        result.Captures.Should().HaveCount(2);
        result.Next.Should().BeEmpty();
        result.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
    }

    [Theory]
    [InlineData(FetchOutcomeType.RateLimited, false)]
    [InlineData(FetchOutcomeType.Blocked, false)]
    [InlineData(FetchOutcomeType.FetchTimeout, true)]
    public async Task ExecuteAsync_ShouldSkipProviderAndKeepRetryDelay_WhenRequestGateIsClosed(FetchOutcomeType outcome, bool isDeferred)
    {
        var client = new FixtureClient();
        var context = new Context { RequestOutcomeType = outcome, RequestRetryAfter = TimeSpan.FromSeconds(17) };

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        result.OutcomeType.Should().Be(outcome);
        result.RetryAfter.Should().Be(context.RequestRetryAfter);
        result.IsDeferred.Should().Be(isDeferred, "a host paused after a hang was not asked for this page");
        result.ResourceUsage.Requests.Should().Be(0);
        client.Calls.Should().BeEmpty();
        var lease = context.RequestLeases.Should().ContainSingle().Subject;
        lease.Completed.Should().BeEmpty();
        lease.IsDisposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(FetchOutcomeType.Ok)]
    [InlineData(FetchOutcomeType.RateLimited)]
    [InlineData(FetchOutcomeType.LoginRequired)]
    public async Task ExecuteAsync_ShouldCompleteAndReleaseTheRequestLease_WhenProviderReturnsAnOutcome(FetchOutcomeType outcome)
    {
        var client = new FixtureClient { OutcomeType = outcome };
        var context = new Context();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        result.OutcomeType.Should().Be(outcome);
        client.Calls.Should().ContainSingle();
        var lease = context.RequestLeases.Should().ContainSingle().Subject;
        lease.Completed.Should().Equal(outcome);
        lease.IsDisposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_ShouldSignalRequestCost_WhenLeaseCompletesOrIsLost(bool isLeaseLost)
    {
        var context = new Context { IsLeaseLost = isLeaseLost };

        var step = () => new InstagramStepBroker(new FixtureClient()).ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);
        if (isLeaseLost)
            await step.Should().ThrowAsync<InvalidOperationException>();
        else
            await step();

        var signal = context.Signals.Should().ContainSingle().Subject;
        (signal.OutcomeType, signal.Requests, signal.Bytes).Should().Be((FetchOutcomeType.Ok, 1L, 100L));
    }

    [Theory]
    [InlineData("https://www.instagram.com/p/ABC/")]
    [InlineData("https://example.test/teplofest/")]
    [InlineData("https://user:password@www.instagram.com/teplofest/")]
    [InlineData("https://www.instagram.com/accounts/")]
    public async Task ExecuteAsync_ShouldNotCallTheProvider_WhenTargetIsNotAProfile(string target)
    {
        var client = new FixtureClient();
        await new InstagramStepBroker(client).ExecuteAsync(Item(target), new Context());

        client.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://www.instagram.com/another.publisher/")]
    [InlineData("https://instagram.com/teplofest/")]
    public async Task ExecuteAsync_ShouldRefuseWithoutProviderAccess_WhenTargetIsOutsideProfileScope(string target)
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item(target), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRefuseTheTarget_WhenSavedProfileScopeIsMissing()
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { Scope = new() });

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldRefuseTheTarget_WhenAccountDiffersFromThePublisherSource()
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { ContentSourceHandle = "teplostore_2022" });

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldUseTheProviderDefaultPageSize_WhenPageSizeIsOmitted()
    {
        var client = new FixtureClient();

        await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { Limits = new() { MaxPages = 1 } });

        client.Calls.Should().ContainSingle().Which.Should().Be(("teplofest", 25, (string?)null));
    }

    [Theory]
    [InlineData("{\"after\":\"cursor\",\"page\":0}")]
    [InlineData("{\"after\":\"cursor\",\"page\":2}")]
    [InlineData("{\"page\":1}")]
    [InlineData("{\"after\":42,\"page\":1}")]
    [InlineData("{\"after\":\"cursor\",\"page\":1,\"scanned\":0}")]
    [InlineData("{\"after\":\"cursor\",\"page\":1,\"scanned\":2}")]
    [InlineData("{\"after\":\"cursor\",\"page\":100,\"scanned\":1}")]
    [InlineData("[]")]
    [InlineData("\"cursor\"")]
    public async Task ExecuteAsync_ShouldRejectBeforeFetching_WhenContinuationIsInvalidOrExhausted(string payload)
    {
        var client = new FixtureClient();
        using var document = JsonDocument.Parse(payload);
        var item = Item("https://www.instagram.com/teplofest/?__harvest_cursor=opaque") with
        {
            Payload = document.RootElement.Clone(),
        };

        var result = await new InstagramStepBroker(client).ExecuteAsync(item, new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.UnexpectedContent);
        client.Calls.Should().BeEmpty();
    }

    private static StepItem Item(string target)
    {
        return new()
        {
            WorkItemId = Guid.NewGuid(), RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), 
            ContentSourceId = Guid.NewGuid(), StepKey = "enumerate", HostKey = "www.instagram.com", Lane = "direct", Target = target,
        };
    }

    private sealed class FixtureClient : IInstagramMediaBroker
    {
        internal FetchOutcomeType OutcomeType { get; init; } = FetchOutcomeType.Ok;
        internal bool ShouldFillRequestedPage { get; init; }
        internal bool ShouldIncludeMalformed { get; init; }
        internal bool IsMalformedOnlyOnFirstPage { get; init; }
        internal bool HasNoCursor { get; init; }
        internal int? RecordCount { get; init; }
        internal List<(string, int, string?)> Calls { get; } = [];
        public Task<InstagramMediaPage> ReadAsync(
            string username,
            int pageSize = 25,
            string? after = null,
            CancellationToken cancellationToken = default)
        {
            Calls.Add((username, pageSize, after));
            return Task.FromResult(new InstagramMediaPage
            {
                OutcomeType = OutcomeType, After = HasNoCursor ? null : "opaque-cursor",
                Media = [.. Enumerable.Range(0, RecordCount ?? (ShouldFillRequestedPage ? pageSize : 1)).Select(index =>
                    ShouldIncludeMalformed && index == 0 && (!IsMalformedOnlyOnFirstPage || after is null)
                    ? JsonSerializer.SerializeToElement(new { id = "invalid" }) : InstagramCaptureTests.Media("Join us at the fashion market", 1))],
                ResourceUsage = new() { Requests = 1, Bytes = 100 },
            });
        }
    }
    private sealed class Context : IStepContext
    {
        internal List<StepSignal> Signals { get; } = [];
        internal List<RequestLease> RequestLeases { get; } = [];
        public FetchOutcomeType RequestOutcomeType { get; init; } = FetchOutcomeType.Ok;
        public TimeSpan? RequestRetryAfter { get; init; }
        public bool IsLeaseLost { get; init; }
        public PipelineScope Scope { get; init; } = new() { Url = "https://www.instagram.com/teplofest/" };
        public PipelineLimits Limits { get; init; } = new() { MaxItems = 2 };
        public int RequestsLeft => throw new NotSupportedException();
        public ResolvedPlan Plan => throw new NotSupportedException();
        public string ContentSourceHandle { get; init; } = "teplofest";
        public ContentSourceModel ContentSource => new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri($"https://www.instagram.com/{ContentSourceHandle}/"), ReadMethod = ContentSourceReadMethod.Api,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
        public HttpClient Http => throw new NotSupportedException();
        public IBrowserRenderer? Browser => null;
        public IChallengeDetector Challenges => throw new NotSupportedException();
        public IUtcClock Clock => SystemUtcClock.Instance;
        public Task<IContentSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default)
        {
            var lease = new RequestLease { OutcomeType = RequestOutcomeType, RetryAfter = RequestRetryAfter, IsLost = IsLeaseLost };
            RequestLeases.Add(lease);
            return Task.FromResult<IContentSourceRequestLease>(lease);
        }

        public Task<IContentSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken)
        {
            return AcquireRequestAsync(cancellationToken);
        }

        public bool IsDestinationAllowed(Uri destination)
        {
            return true;
        }

        public Task<T> RunOperationAsync<T>(
            string key,
            Func<Task<T>> execute,
            Func<T, StepOperationResult>? describe = null)
        {
            return execute();
        }

        public void Observe(StepSignal signal)
        {
            Signals.Add(signal);
        }
    }

    private sealed class RequestLease : IContentSourceRequestLease
    {
        public FetchOutcomeType OutcomeType { get; init; }
        public TimeSpan? RetryAfter { get; init; }
        internal List<FetchOutcomeType> Completed { get; } = [];
        internal bool IsDisposed { get; private set; }
        internal bool IsLost { get; init; }
        public Task CompleteAsync(FetchOutcomeType outcome, CancellationToken cancellationToken = default)
        {
            if (IsLost)
                throw new InvalidOperationException("The lease's connection is gone.");
            Completed.Add(outcome);
            return Task.CompletedTask;
        }

        public Task CompleteAsync(
            FetchOutcomeType outcome,
            TimeSpan? cooldown,
            CancellationToken cancellationToken)
        {
            return CompleteAsync(outcome, cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
