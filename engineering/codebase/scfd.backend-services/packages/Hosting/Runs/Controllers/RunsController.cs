using WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Containers;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Harvest.Pipelines;
using WoW.Two.Sdk.Beta.Be.Harvest.Registration;
using WoW.Two.Sdk.Beta.Be.Harvest.Runs;
using WoW.Two.Sdk.Beta.Be.Harvest.Sources;
using WoW.Two.Sdk.Beta.Be.Harvest.Tenants;
using WoW.Two.Sdk.Beta.Be.Web.Contracts;
using WoW.Two.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Queries;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.ApiOperations.Runs.Commands;
using WoW.Two.Sdk.Beta.Be.Mediator;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Hosting.Runs.Controllers;

/// <summary>Controls runs while keeping each tenant inside its containers.</summary>
[ApiController]
[Route("api/runs")]
public sealed class RunsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Queues work in a writable pipeline.</summary>
    [HttpPost]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRun)]
    public async Task<IActionResult> Start([FromBody] StartRunRequest request, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var command = new StartPipelineRunCommand(request.PipelineId, request.Kind, resolvedCaller);
        var result = await sender.SendAsync(command, ct);

        return result.Match<IActionResult>(
            success => Accepted(ApiResponse<RunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Lists recent runs of a visible pipeline.</summary>
    [HttpGet]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> List([FromQuery] Guid pipelineId, [FromQuery] int limit = 50,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListRunsQuery(pipelineId, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<RunModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads one keyset page of a visible source's runs across its pipelines, newest queued first, with the source's
    /// run counts per pipeline over its whole history.</summary>
    /// <param name="sourceId">The source.</param>
    /// <param name="pipelineId">The pipeline whose runs to keep; none keeps every pipeline of the source.</param>
    /// <param name="needsAttention">Keep only the runs that need attention (<c>true</c>) or only the others (<c>false</c>).</param>
    /// <param name="from">Keep the runs that finished at or after this ISO-8601 moment; with <paramref name="to"/>, before it.</param>
    /// <param name="to">Keep the runs that finished before this ISO-8601 moment, excluded.</param>
    /// <param name="pageToken">The <c>nextPageToken</c> of the previous page; none reads the first page.</param>
    /// <param name="pageSize">The page size, clamped to 1–100; none takes 30.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Runs)]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<SourceRunPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBySource(Guid sourceId, [FromQuery] Guid? pipelineId, [FromQuery] bool? needsAttention,
        [FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] string? pageToken, [FromQuery] int? pageSize,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var query = new SourceRunQuery
        {
            PipelineId = pipelineId, NeedsAttention = needsAttention, From = from, To = to, PageToken = pageToken, PageSize = pageSize,
        };
        var result = await sender.SendAsync(new ListSourceRunsQuery(sourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceRunPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a run in a visible container.</summary>
    [HttpGet("{runId:guid}")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Get(Guid runId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new GetRunQuery(runId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<RunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads an authorized run's individual step attempts.</summary>
    [HttpGet("{runId:guid}/audit")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Audit(Guid runId, [FromQuery] int offset = 0, [FromQuery] int limit = 100,
        [FromQuery] bool newestFirst = false, CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListRunAttemptsQuery(runId, offset, limit, newestFirst, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<RunAttemptModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Cancels outstanding work without removing its history.</summary>
    [HttpPost("{runId:guid}/cancel")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRun)]
    public async Task<IActionResult> Cancel(Guid runId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new CancelRunCommand(runId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<RunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Pauses or resumes a writable pipeline.</summary>
    [HttpPost("/api/pipelines/{pipelineId:guid}/pause")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesManage)]
    public async Task<IActionResult> Pause(Guid pipelineId, [FromBody] PausePipelineRequest request, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetPipelinePausedCommand(pipelineId, request.Paused, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads host lanes without exposing another container's queue.</summary>
    [HttpGet("/api/hosts")]
    [Authorize(Policy = HarvestScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Hosts([FromQuery] Guid containerId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new ListRunHostsQuery(containerId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<HostHealthModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets the reading pace of a source's host, which every source on that host shares (operator only).</summary>
    [HttpPut("/" + RegistrationRouteConstants.Sources + "/{sourceId:guid}/" + SourceRouteConstants.Reading)]
    [Authorize(Policy = AccessPolicies.ManageSources)]
    public async Task<IActionResult> SetReadingPace(Guid sourceId, [FromBody] SetReadingPaceRequest request, CancellationToken ct)
    {
        var result = await sender.SendAsync(new SetSourceReadingPaceCommand(sourceId, request.MinDelayMs), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<SourceHealthModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
