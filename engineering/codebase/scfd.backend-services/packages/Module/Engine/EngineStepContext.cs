using WoW.Two.Sdk.Beta.Be.Sources.Challenges;
using WoW.Two.Sdk.Beta.Be.Sources.Rendering;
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
    public ResolvedPlan Plan { get; } = plan;
    public PostSourceModel PostSource { get; } = source;
    public PipelineScope Scope { get; } = scope;
    public PipelineLimits Limits { get; init; } = new();
    internal AdapterDescriptor? Adapter { get; init; }
    internal IFetchHostRepository? HostRequests { get; init; }
    public HttpClient Http { get; } = http;
    public IChallengeDetector Challenges { get; } = challenges;
    public TimeProvider Clock { get; } = clock;
    public IBrowserRenderer? Browser { get; } = browser;
    internal List<StepSignal> Signals { get; } = [];

    public bool IsDestinationAllowed(Uri destination) =>
        !Scope.IsRestrictedToPath || RunPlanner.IsInScope(destination.AbsoluteUri, PostSource, Scope, Adapter);

    public Task<IPostSourceRequestLease> AcquireRequestAsync(CancellationToken cancellationToken = default) =>
        PostSourceRequestGate.AcquireAsync(HostRequests ?? throw new InvalidOperationException("Durable request pacing is not registered."),
            Plan.HostKey, Clock, cancellationToken, Plan.Requirements.MinDelay, Plan.Requirements.ShouldQueueAtHostPace);

    public Task<IPostSourceRequestLease> AcquireRequestAsync(TimeSpan minimumDelay, CancellationToken cancellationToken) =>
        PostSourceRequestGate.AcquireAsync(HostRequests ?? throw new InvalidOperationException("Durable request pacing is not registered."),
            Plan.HostKey, Clock, cancellationToken, Plan.Requirements.MinDelay > minimumDelay ? Plan.Requirements.MinDelay : minimumDelay,
            queueAtHostPace: true);

    public Task<T> RunOperationAsync<T>(string key, Func<Task<T>> execute, Func<T, StepOperationResult>? describe = null)
        => trace.RunAsync(key, execute, describe);

    public void Observe(StepSignal signal)
    {
        Signals.Add(signal);
    }
}
