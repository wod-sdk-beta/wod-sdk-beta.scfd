using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Defines the writes of a stored pipeline's schedules that leave its other values alone.</summary>
internal interface IPipelineScheduleService
{
    /// <summary>Turns the asked schedules on as they are stored now and writes no other value of an operator.</summary>
    /// <remarks>Leaves off what an operator or the auto-off turned off; read the pipeline again for the outcome.</remarks>
    /// <param name="pipelineId">The stored pipeline's id.</param>
    /// <param name="schedules">The capture and check rows to turn on; one the pipeline lacks is added as declared.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success, also when nothing was left to turn on; <c>NotFound</c> for an unknown pipeline.</returns>
    Task<Result> TurnOnAsync(
        Guid pipelineId,
        IReadOnlyList<ScheduleDeclaration> schedules,
        CancellationToken cancellationToken = default);

    /// <summary>Changes one schedule as an operator does, over the row as it is stored now.</summary>
    /// <remarks>A row left off is marked as turned off by the operator, whether it was on, off or missing before.</remarks>
    /// <param name="pipelineId">The stored pipeline's id.</param>
    /// <param name="type">The capture, check or refresh row; one the pipeline lacks is added.</param>
    /// <param name="change">Sets the switch and the cadence; for a missing row it gets an interval without a length.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns><c>NotFound</c> for an unknown pipeline, <c>Validation</c> for a row it cannot hold.</returns>
    Task<Result> ChangeAsync(
        Guid pipelineId,
        WorkType type,
        Func<ScheduleDeclaration, ScheduleDeclaration> change,
        CancellationToken cancellationToken = default);
}
