using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Collects observations from one claimed step without making network calls inside a transaction.</summary>
internal sealed class EngineStepContext(
    ResolvedPlan plan,
    PostSourceModel source,
    HttpClient http,
    IChallengeDetector challenges,
    TimeProvider clock,
    IBrowserRenderer? browser,
    PipelineScope scope,
    StepTrace trace) : IStepContext
{
    /// <inheritdoc />
    public ResolvedPlan Plan { get; } = plan;
    /// <inheritdoc />
    public PostSourceModel PostSource { get; } = source;
    /// <inheritdoc />
    public PipelineScope Scope { get; } = scope;
    /// <inheritdoc />
    public PipelineLimits Limits { get; init; } = new();
    internal AdapterDescriptor? Adapter { get; init; }
    internal IFetchHostRepository? HostRequests { get; init; }
    /// <inheritdoc />
    public HttpClient Http { get; } = http;
    /// <inheritdoc />
    public IChallengeDetector Challenges { get; } = challenges;
    /// <inheritdoc />
    public TimeProvider Clock { get; } = clock;
    /// <inheritdoc />
    public IBrowserRenderer? Browser { get; } = browser;
    internal List<StepSignal> Signals { get; } = [];

    /// <inheritdoc />
    public bool IsDestinationAllowed(Uri destination) =>
        !Scope.IsRestrictedToPath || RunPlanner.IsInScope(destination.AbsoluteUri, PostSource, Scope, Adapter);

    /// <inheritdoc />
    public Task<IPostSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default) =>
        PostSourceRequestGate.AcquireAsync(HostRequests ?? throw new InvalidOperationException("Durable request pacing is not registered."),
            Plan.HostKey, Clock, cancellationToken, Plan.Requirements.MinDelay, Plan.Requirements.ShouldQueueAtHostPace);

    /// <inheritdoc />
    public Task<IPostSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken) =>
        PostSourceRequestGate.AcquireAsync(HostRequests ?? throw new InvalidOperationException("Durable request pacing is not registered."),
            Plan.HostKey, Clock, cancellationToken, Plan.Requirements.MinDelay > minimumDelay ? Plan.Requirements.MinDelay : minimumDelay,
            queueAtHostPace: true);

    /// <inheritdoc />
    public Task<T> RunOperationAsync<T>(string key, Func<Task<T>> execute, Func<T, StepOperationResult>? describe = null)
        => trace.RunAsync(key, execute, describe);

    /// <inheritdoc />
    public void Observe(StepSignal signal)
    {
        Signals.Add(signal);
    }
}
