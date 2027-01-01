using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Collects observations from one claimed step without making network calls inside a transaction.</summary>
internal sealed class EngineStepContext(
    ResolvedPlan plan,
    ContentSourceModel source,
    HttpClient http,
    IChallengeDetector challenges,
    IUtcClock clock,
    TimeProvider timeProvider,
    IBrowserRenderer? browser,
    PipelineScope scope,
    StepTrace trace) : IStepContext
{
    /// <inheritdoc />
    public ResolvedPlan Plan { get; } = plan;
    /// <inheritdoc />
    public ContentSourceModel ContentSource { get; } = source;
    /// <inheritdoc />
    public PipelineScope Scope { get; } = scope;
    /// <inheritdoc />
    public PipelineLimits Limits { get; init; } = new();
    /// <inheritdoc />
    public int RequestsLeft { get; init; }
    internal AdapterDescriptor? Adapter { get; init; }
    internal IFetchHostRepository? HostRequests { get; init; }
    /// <inheritdoc />
    public HttpClient Http { get; } = http;
    /// <inheritdoc />
    public IChallengeDetector Challenges { get; } = challenges;
    /// <inheritdoc />
    public IUtcClock Clock { get; } = clock;
    /// <inheritdoc />
    public IBrowserRenderer? Browser { get; } = browser;
    internal List<StepSignal> Signals { get; } = [];
    /// <summary>Gets what the observed answers cost, for a step that threw instead of reporting it.</summary>
    internal FetchResourceUsage Observed => new() { Requests = Signals.Sum(signal => signal.Requests), Bytes = Signals.Sum(signal => signal.Bytes) };

    /// <inheritdoc />
    public bool IsDestinationAllowed(Uri destination)
    {
        return !Scope.IsRestrictedToPath
            || RunPlanner.IsInScope(destination.AbsoluteUri, ContentSource, Scope, Adapter);
    }

    /// <inheritdoc />
    public Task<IContentSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default)
    {
        return AcquireAsync(Plan.Requirements.MinDelay, Plan.Requirements.ShouldQueueAtHostPace, cancellationToken);
    }

    /// <inheritdoc />
    public Task<IContentSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken)
    {
        return AcquireAsync(Plan.Requirements.MinDelay > minimumDelay ? Plan.Requirements.MinDelay : minimumDelay, queueAtHostPace: true,
            cancellationToken);
    }

    private async Task<IContentSourceRequestLease> AcquireAsync(
        TimeSpan? minimumDelay,
        bool queueAtHostPace,
        CancellationToken ct)
    {
        // The host's turn may be minutes away.
        await trace.PublishEndAsync();
        var lease = await ContentSourceRequestGate.AcquireAsync(
            HostRequests ?? throw new InvalidOperationException("Durable request pacing is not registered."),
            Plan.HostKey, Clock, timeProvider, ct, minimumDelay, queueAtHostPace);
        trace.LeaseConnection = (lease as IStoreHostLease)?.Connection;

        return lease;
    }

    /// <inheritdoc />
    public Task<T> RunOperationAsync<T>(
        string key,
        Func<Task<T>> execute,
        Func<T, StepOperationResult>? describe = null)
    {
        return trace.RunAsync(key, execute, describe);
    }

    /// <inheritdoc />
    public void Observe(StepSignal signal)
    {
        Signals.Add(signal);
    }
}
