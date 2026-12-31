using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Controllers;

/// <summary>Exposes pipelines over HTTP; only the operator declares or changes one.</summary>
[ApiController]
[Route(RegistrationRouteConstants.Pipelines)]
public sealed class PipelinesController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Declares a pipeline; operator only, so a tenant key holding <c>pipelines:manage</c> gets 403.</summary>
    /// <param name="declaration">The pipeline to declare.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPost]
    [Authorize(Policy = AccessPolicies.Operator)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status201Created)]
    public async Task<IActionResult> Declare([FromBody] PipelineDeclaration declaration, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new DeclarePipelineCommand(declaration, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => StatusCode(StatusCodes.Status201Created, ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Edits the saved scope and cadence; operator only, since every subscriber shares the pipeline.</summary>
    /// <param name="pipelineId">The pipeline's identifier.</param>
    /// <param name="update">The replacement name, scope and schedules, and any limits to set.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpPut("{pipelineId:guid}")]
    [Authorize(Policy = AccessPolicies.Operator)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesManage)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Update(
        Guid pipelineId,
        [FromBody] PipelineUpdate update,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new UpdatePipelineCommand(pipelineId, update, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a pipeline.</summary>
    /// <param name="pipelineId">The pipeline's identifier.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("{pipelineId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<PipelineModel>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid pipelineId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetPipelineQuery(pipelineId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets all pipelines.</summary>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<IReadOnlyList<PipelineModel>>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PipelineGetAllQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PipelineModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads discovery, Post FollowUp Capture and processing for a visible section.</summary>
    [HttpGet("{pipelineId:guid}/stages")]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Stages(Guid pipelineId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PipelineStageGetAllQuery(pipelineId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<PipelineStageModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets one stage's independent settings and cadence; operator only, as the pipeline update is.</summary>
    [HttpPut("{pipelineId:guid}/stages")]
    [Authorize(Policy = AccessPolicies.Operator)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesManage)]
    public async Task<IActionResult> SaveStage(
        Guid pipelineId,
        [FromBody] ScheduleDeclaration schedule,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SavePipelineStageCommand(pipelineId, schedule, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<bool>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a section's persisted discoveries before and after detail capture, one page per cursor.</summary>
    [HttpGet("{pipelineId:guid}/discoveries")]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Discoveries(
        Guid pipelineId,
        [FromQuery] string? status,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new PipelineDiscoveryGetAllQuery(pipelineId, new PipelineDiscoveryPage(status, cursor, limit), resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<CursorPage<PipelineDiscoveryModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
