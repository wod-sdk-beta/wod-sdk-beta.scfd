using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Ai.Budgets;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Processing.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace Scfd.Api.Processing;

/// <summary>Exposes the operator controls of the AI passes: re-runs, eval sets and the spend guard's reading.</summary>
/// <remarks>Each route mirrors a <c>processing</c> host verb of the same name.</remarks>
[ApiController]
[Authorize(Policy = AccessPolicies.ManageStorage)]
public sealed class ProcessingController(ISender sender) : ControllerBase
{
    /// <summary>Queues a re-run, or with <c>isDryRun</c> counts it and estimates its cost without queueing.</summary>
    /// <param name="request">The scope (posts, sources or all sources), the filters and the use cases.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns><c>202</c> with the run and its status route; <c>200</c> with the counts of a dry run.</returns>
    [HttpPost(ProcessingRouteConstants.Reruns)]
    [ProducesResponseType<ApiResponse<PostRerunModel>>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ApiResponse<PostRerunModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Rerun([FromBody] PostRerunRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new RerunPostProcessingCommand(request), ct);

        return result.Match<IActionResult>(
            success => success.Data.RunId is { } runId ? Accepted($"/{ProcessingRouteConstants.Reruns}/{runId:D}", ApiResponse<PostRerunModel>.Ok(success.Data)) : Ok(ApiResponse<PostRerunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a re-run's record and what of it the queues still hold.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet(ProcessingRouteConstants.Reruns + "/{runId:guid}")]
    [ProducesResponseType<ApiResponse<PostRerunStatusModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Status(Guid runId, CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadProcessingRunQuery(runId), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostRerunStatusModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Counts the posts parked in each use case, whether or not a re-run queued them.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet(ProcessingRouteConstants.Status)]
    [ProducesResponseType<ApiResponse<PostProcessingStatusModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Parked(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadProcessingStatusQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostProcessingStatusModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads the AI spend of the current window against its limit, with its state and costs.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet(ProcessingRouteConstants.Budget)]
    [ProducesResponseType<ApiResponse<BudgetReading>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Budget(CancellationToken ct)
    {
        var result = await sender.SendAsync(new ReadProcessingBudgetQuery(), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<BudgetReading>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Adds a seeded sample of stored posts to an eval set, creating the set when missing.</summary>
    /// <param name="request">The set, the use case, the sources and the sample.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost(ProcessingRouteConstants.EvalSets)]
    [ProducesResponseType<ApiResponse<PostEvalSetModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> EvalSet([FromBody] PostEvalSetRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new BuildProcessingEvalSetCommand(request), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PostEvalSetModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
