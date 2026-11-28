using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Controllers;

/// <summary>Exposes pipelines over HTTP: <c>pipelines:manage</c> declares — the operator anywhere, a tenant in its own
/// private containers; <c>pipelines:read</c> reads the pool's and its own.</summary>
[ApiController]
[Route(RegistrationRouteConstants.Pipelines)]
public sealed class PipelinesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Declares a pipeline.</summary>
    /// <param name="declaration">The pipeline to declare.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = HarvestScopeConstants.PipelinesManage)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Declare([FromBody] PipelineDeclaration declaration, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new DeclarePipelineCommand(declaration, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Edits the saved scope and cadence in a container the caller owns.</summary>
    /// <param name="pipelineId">The pipeline's identifier.</param>
    /// <param name="update">The replacement name, scope and schedules, and any limits to set (operator only).</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("{pipelineId:guid}")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesManage)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(Guid pipelineId, [FromBody] PipelineUpdate update, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new UpdatePipelineCommand(pipelineId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a pipeline in a container the caller may see.</summary>
    /// <param name="pipelineId">The pipeline's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{pipelineId:guid}")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid pipelineId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPipelineQuery(pipelineId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists a container's pipelines.</summary>
    /// <param name="containerId">The container.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PipelineModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery(Name = RegistrationRouteConstants.ContainerIdParameter)] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPipelinesQuery(containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PipelineModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads discovery, harvest and processing for a visible section.</summary>
    [HttpGet("{pipelineId:guid}/stages")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Stages(Guid pipelineId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPipelineStagesQuery(pipelineId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PipelineStageModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets one stage's independent settings and cadence; <c>pipelines:manage</c>, like the pipeline update that
    /// writes the same stage settings.</summary>
    [HttpPut("{pipelineId:guid}/stages")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesManage)]
    public async Task<IActionResult> SaveStage(Guid pipelineId, [FromBody] ScheduleDeclaration schedule, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SavePipelineStageCommand(pipelineId, schedule, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<bool>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a section's persisted discoveries before and after detail capture.</summary>
    [HttpGet("{pipelineId:guid}/discoveries")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Discoveries(Guid pipelineId, [FromQuery] string? state, [FromQuery] int offset = 0,
        [FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListPipelineDiscoveriesQuery(pipelineId, state, offset, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PipelineDiscoveryModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Holds the refusal a tenant gets for a stage's request gap or parallel fetches.</summary>
    private const string OperatorPacing =
        "Only an operator sets a stage's request gap and parallel fetches; they pace a host every tenant shares.";
}
