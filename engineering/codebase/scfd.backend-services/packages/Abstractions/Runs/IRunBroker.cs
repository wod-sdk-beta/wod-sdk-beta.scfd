using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Queues, inspects and cancels durable pipeline executions.</summary>
public interface IRunBroker
{
    /// <summary>Queues a manual execution; concurrent requests join an existing active run.</summary>
    Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkType kind = WorkType.Capture, CancellationToken cancellationToken = default);
    /// <summary>Reads a run.</summary>
    Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Lists the most recent executions of a pipeline.</summary>
    Task<Result<IReadOnlyList<RunModel>>> ListAsync(Guid pipelineId, int limit = 50, CancellationToken cancellationToken = default);
    /// <summary>Reads one keyset page of a source's runs, newest queued first, with the source's run counts.</summary>
    /// <param name="contentSourceId">The source whose pipelines' runs to read.</param>
    /// <param name="query">The pipeline and attention filters, the page token and the page size.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page, <c>NotFound</c> for an unknown source or <c>Validation</c> for a bad token/range.</returns>
    Task<Result<ContentSourceRunPage>> ListByContentSourceAsync(Guid contentSourceId, ContentSourceRunQuery query, CancellationToken cancellationToken = default);
    /// <summary>Requests cancellation and fences outstanding work.</summary>
    Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default);
    /// <summary>Pauses or resumes a pipeline without discarding its history.</summary>
    Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool isPaused, CancellationToken cancellationToken = default);
    /// <summary>Reads host health limited to a container.</summary>
    Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default);
    /// <summary>Sets the least gap between two requests to a source's host, shared by its sources.</summary>
    /// <param name="contentSourceId">The source whose host to pace.</param>
    /// <param name="minDelayMs">The gap in milliseconds; see <see cref="ContentSourceConstants"/> for its limits.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The host's health; <c>NotFound</c> for an unknown source, <c>Validation</c> for a bad gap.</returns>
    Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(Guid contentSourceId, int minDelayMs, CancellationToken cancellationToken = default);
}
