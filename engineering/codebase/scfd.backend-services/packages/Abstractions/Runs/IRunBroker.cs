using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Queues, inspects and cancels durable pipeline executions.</summary>
public interface IRunBroker
{
    /// <summary>Queues a manual execution; concurrent requests join an existing active run.</summary>
    Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkType kind = WorkType.Capture, CancellationToken cancellationToken = default);
    /// <summary>Reads a run.</summary>
    Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Lists the most recent executions of a pipeline.</summary>
    Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipelineId, int limit = 50, CancellationToken cancellationToken = default);
    /// <summary>Reads one keyset page of the runs of every pipeline of a source, newest queued first, with the source's run
    /// counts over its whole history.</summary>
    /// <remarks>
    /// The completion range is half-open. Its start must precede its end when both are supplied.
    /// Set the attention filter to true for runs needing attention or false for the remaining runs.
    /// The page size is clamped to 1 through <see cref="PostSourceRunQuery.MaxPageSize"/> and defaults to
    /// <see cref="PostSourceRunQuery.DefaultPageSize"/>.
    /// </remarks>
    /// <param name="postSourceId">The source whose pipelines' runs to read.</param>
    /// <param name="query">The pipeline and attention filters, the page token and the page size.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>
    /// The page, <c>NotFound</c> for an unknown source or <c>Validation</c> for an invalid token or range.
    /// An invalid token carries <see cref="RunErrors.PageTokenInvalidKey"/>.
    /// </returns>
    Task<Result<PostSourceRunPage>> ListByPostSourceAsync(Guid postSourceId, PostSourceRunQuery query, CancellationToken cancellationToken = default);
    /// <summary>Requests cancellation and fences outstanding work.</summary>
    Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Pauses or resumes a pipeline without discarding its history.</summary>
    Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool isPaused, CancellationToken cancellationToken = default);
    /// <summary>Reads host health limited to a container.</summary>
    Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default);
    /// <summary>Sets the least gap between two requests to a source's host, which every source on that host shares.</summary>
    /// <param name="postSourceId">The source whose host to pace.</param>
    /// <param name="minDelayMs">The gap in milliseconds, <see cref="PostSourceConstants.MinReadingDelayMs"/>–<see cref="PostSourceConstants.MaxReadingDelayMs"/>.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source's host health; <c>NotFound</c> for an unknown source, <c>Validation</c> for a gap out of range.</returns>
    Task<Result<PostSourceHealthModel>> SetReadingPaceAsync(Guid postSourceId, int minDelayMs, CancellationToken cancellationToken = default);
}
