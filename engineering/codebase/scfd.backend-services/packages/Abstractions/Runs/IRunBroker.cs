using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Queues, inspects and cancels durable pipeline executions.</summary>
public interface IRunBroker
{
    /// <summary>Queues a manual execution; concurrent requests join an existing active run.</summary>
    Task<Result<RunModel>> StartAsync(
        Guid pipelineId,
        WorkType kind = WorkType.Capture,
        CancellationToken cancellationToken = default);
    /// <summary>Reads a run with the listings it was asked to collect.</summary>
    Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Gets the newest runs of each named pipeline, or of every pipeline when none is named.</summary>
    /// <param name="pipelineIds">At most <see cref="RunListConstants.MaxNamedPipelines"/>; empty reads all.</param>
    /// <param name="limit">How many runs of each pipeline, 1 to <see cref="RunListConstants.MaxLimit"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>Newest queued first; <c>NotFound</c> for an unknown pipeline, <c>Validation</c> outside the bounds.</returns>
    Task<Result<IReadOnlyList<RunModel>>> GetAllAsync(
        IReadOnlyCollection<Guid> pipelineIds,
        int limit,
        CancellationToken cancellationToken = default);
    /// <summary>Reads one keyset page of a source's runs, newest queued first, with the source's run counts.</summary>
    /// <param name="contentSourceId">The source whose pipelines' runs to read.</param>
    /// <param name="query">The pipeline and attention filters, the page token and the page size.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page, <c>NotFound</c> for an unknown source or <c>Validation</c> for a bad token/range.</returns>
    Task<Result<ContentSourceRunPage>> GetAllByContentSourceAsync(
        Guid contentSourceId,
        ContentSourceRunQuery query,
        CancellationToken cancellationToken = default);
    /// <summary>Reads what each step of a run did, in the order the steps first started.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>A row per operation key, none before one is recorded; <c>NotFound</c> for an unknown run.</returns>
    Task<Result<IReadOnlyList<RunStepModel>>> GetAllStepsAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Requests cancellation and fences outstanding work.</summary>
    Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Pauses or resumes a pipeline without discarding its history.</summary>
    Task<Result<PipelineModel>> SetPausedAsync(
        Guid pipelineId,
        bool isPaused,
        CancellationToken cancellationToken = default);
    /// <summary>Reads every host's health.</summary>
    Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default);
    /// <summary>Sets the least gap between two requests to a source's host, shared by its sources.</summary>
    /// <param name="contentSourceId">The source whose host to pace.</param>
    /// <param name="minDelayMs">The gap in milliseconds; see <see cref="ContentSourceConstants"/> for its limits.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The host's health; <c>NotFound</c> for an unknown source, <c>Validation</c> for a bad gap.</returns>
    Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(
        Guid contentSourceId,
        int minDelayMs,
        CancellationToken cancellationToken = default);
}
