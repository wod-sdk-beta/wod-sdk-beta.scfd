using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Defines a product setup's switch of a stored pipeline's schedules.</summary>
internal interface IPipelineScheduleService
{
    /// <summary>Turns the asked schedules on as they are stored now and writes no other value of an operator.</summary>
    /// <remarks>Leaves off what an operator or the auto-off turned off; read the pipeline again for the outcome.</remarks>
    /// <param name="pipelineId">The stored pipeline's id.</param>
    /// <param name="schedules">The capture and check rows to turn on; one the pipeline lacks is added as declared.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success, also when nothing was left to turn on; <c>NotFound</c> for an unknown pipeline.</returns>
    Task<Result> TurnOnAsync(Guid pipelineId, IReadOnlyList<ScheduleDeclaration> schedules, CancellationToken cancellationToken = default);
}
