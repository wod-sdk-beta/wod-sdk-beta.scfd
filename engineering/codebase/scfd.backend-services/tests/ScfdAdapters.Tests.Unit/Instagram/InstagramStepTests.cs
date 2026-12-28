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
    public async Task Pagination_is_bounded_and_never_claims_complete_enumeration()
    {
        var client = new FixtureClient();
        var broker = new InstagramStepBroker(client);
        var context = new Context();
        var first = await broker.ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        first.Captures.Should().ContainSingle();
        first.IsEnumerationComplete.Should().BeFalse();
        first.Next.Should().ContainSingle();
        first.Next.Single().Target.Should().StartWith("https://www.instagram.com/teplofest/?__harvest_cursor=");
        first.Next.Single().Target.Should().NotContain("opaque-cursor");
        var continuation = first.Next.Single();
        var last = await broker.ExecuteAsync(Item(continuation.Target) with { Payload = continuation.Payload }, context);

        last.Next.Should().BeEmpty();
        last.Message.Should().Contain("post limit");
        last.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        last.IsEnumerationComplete.Should().BeFalse();
        client.Calls.Should().Equal(("teplofest", 2, (string?)null), ("teplofest", 1, "opaque-cursor"));
        context.Signals.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(70)]
    [InlineData(100)]
    public async Task Post_budget_shrinks_the_last_request_and_counts_malformed_and_repeated_records(int maximum)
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
    public async Task An_all_malformed_response_still_reports_the_examined_post_limit()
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
    public async Task Excessive_short_pages_stop_at_the_internal_safety_limit()
    {
        var client = new FixtureClient();
        var item = Item("https://www.instagram.com/teplofest/?__harvest_cursor=opaque") with
        {
            Payload = JsonSerializer.SerializeToElement(new { after = "opaque-cursor", page = 99, scanned = 99, recognized = 99 }),
        };

        var result = await new InstagramStepBroker(client).ExecuteAsync(item, new Context { Limits = new() { MaxItems = 2000 } });

        result.Next.Should().BeEmpty();
        result.CompletionReasonType.Should().Be(RunReasonType.PageLimit);
        result.Message.Should().Contain("safety limit");
    }

    [Fact]
    public async Task Malformed_page_continues_to_the_next_page_with_the_remaining_post_budget()
    {
        var client = new FixtureClient { ShouldIncludeMalformed = true, IsMalformedOnlyOnFirstPage = true };
        var broker = new InstagramStepBroker(client);
        var context = new Context { Limits = new() { MaxItems = 2 } };

        var first = await broker.ExecuteAsync(Item("https://www.instagram.com/teplofest/"), context);

        first.OutcomeType.Should().Be(FetchOutcomeType.Ok);
        first.Captures.Should().BeEmpty();
        first.Message.Should().Contain("malformed");
        var next = first.Next.Should().ContainSingle().Subject;
        var last = await broker.ExecuteAsync(Item(next.Target) with { Payload = next.Payload }, context);

        last.Captures.Should().ContainSingle();
        last.CompletionReasonType.Should().Be(RunReasonType.ItemLimit);
        last.Next.Should().BeEmpty();
        client.Calls.Select(call => call.Item2).Should().Equal(2, 1);
    }

    [Fact]
    public async Task Oversized_terminal_response_reports_the_post_limit_when_records_are_discarded()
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
    public async Task A_closed_request_gate_prevents_provider_access_and_preserves_the_retry_delay(FetchOutcomeType outcome, bool isDeferred)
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
    public async Task Provider_outcomes_complete_and_release_the_shared_request_lease(FetchOutcomeType outcome)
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
    [InlineData("https://www.instagram.com/p/ABC/")]
    [InlineData("https://example.test/teplofest/")]
    [InlineData("https://user:password@www.instagram.com/teplofest/")]
    [InlineData("https://www.instagram.com/accounts/")]
    public async Task Non_profile_targets_do_not_call_the_provider(string target)
    {
        var client = new FixtureClient();
        await new InstagramStepBroker(client).ExecuteAsync(Item(target), new Context());

        client.Calls.Should().BeEmpty();
    }

    [Theory]
    [InlineData("https://www.instagram.com/another.publisher/")]
    [InlineData("https://instagram.com/teplofest/")]
    public async Task Target_outside_the_frozen_profile_scope_is_refused_without_provider_access(string target)
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item(target), new Context());

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Missing_saved_profile_scope_is_not_permission_to_collect_a_target()
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { Scope = new() });

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task A_pipeline_cannot_collect_a_different_account_than_its_publisher_source()
    {
        var client = new FixtureClient();

        var result = await new InstagramStepBroker(client).ExecuteAsync(Item("https://www.instagram.com/teplofest/"),
            new Context { ContentSourceHandle = "teplostore_2022" });

        result.OutcomeType.Should().Be(FetchOutcomeType.NotApproved);
        client.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Omitted_page_size_uses_the_provider_default_without_a_host_setting()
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
    public async Task Invalid_continuation_or_exhausted_saved_limit_is_rejected_before_fetching(string payload)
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

    private static StepItem Item(string target) => new()
    {
        WorkItemId = Guid.NewGuid(), RunId = Guid.NewGuid(), PipelineId = Guid.NewGuid(), 
        ContentSourceId = Guid.NewGuid(), StepKey = "enumerate", HostKey = "www.instagram.com", Lane = "direct", Target = target,
    };
    private sealed class FixtureClient : IInstagramMediaBroker
    {
        internal FetchOutcomeType OutcomeType { get; init; } = FetchOutcomeType.Ok;
        internal bool ShouldFillRequestedPage { get; init; }
        internal bool ShouldIncludeMalformed { get; init; }
        internal bool IsMalformedOnlyOnFirstPage { get; init; }
        internal bool HasNoCursor { get; init; }
        internal int? RecordCount { get; init; }
        internal List<(string, int, string?)> Calls { get; } = [];
        public Task<InstagramMediaPage> ReadAsync(string username, int pageSize = 25, string? after = null, CancellationToken cancellationToken = default)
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
        public PipelineScope Scope { get; init; } = new() { Url = "https://www.instagram.com/teplofest/" };
        public PipelineLimits Limits { get; init; } = new() { MaxItems = 2 };
        public ResolvedPlan Plan => throw new NotSupportedException();
        public string ContentSourceHandle { get; init; } = "teplofest";
        public ContentSourceModel ContentSource => new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Instagram, Url = new Uri($"https://www.instagram.com/{ContentSourceHandle}/"), ReadMethod = ContentSourceReadMethod.Api,
            IsAiAllowed = false, RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
        public HttpClient Http => throw new NotSupportedException();
        public IBrowserRenderer? Browser => null;
        public IChallengeDetector Challenges => throw new NotSupportedException();
        public IUtcClock Clock => SystemUtcClock.Instance;
        public Task<IContentSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default)
        {
            var lease = new RequestLease { OutcomeType = RequestOutcomeType, RetryAfter = RequestRetryAfter };
            RequestLeases.Add(lease);
            return Task.FromResult<IContentSourceRequestLease>(lease);
        }
        public Task<IContentSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken) =>
            AcquireRequestAsync(cancellationToken);
        public bool IsDestinationAllowed(Uri destination) => true;
        public Task<T> RunOperationAsync<T>(string key, Func<Task<T>> execute, Func<T, StepOperationResult>? describe = null) => execute();
        public void Observe(StepSignal signal) => Signals.Add(signal);
    }

    private sealed class RequestLease : IContentSourceRequestLease
    {
        public FetchOutcomeType OutcomeType { get; init; }
        public TimeSpan? RetryAfter { get; init; }
        internal List<FetchOutcomeType> Completed { get; } = [];
        internal bool IsDisposed { get; private set; }
        public Task CompleteAsync(FetchOutcomeType outcome, CancellationToken cancellationToken = default)
        {
            Completed.Add(outcome);
            return Task.CompletedTask;
        }
        public Task CompleteAsync(FetchOutcomeType outcome, TimeSpan? cooldown, CancellationToken cancellationToken) =>
            CompleteAsync(outcome, cancellationToken);
        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
