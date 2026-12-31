using WoD.Sdk.Beta.Be.Scfd.Hosting.Registration.Access;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Web.Contracts;
using WoD.Sdk.Beta.Be.Web.ExceptionHandling.Extensions;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Queries;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Runs.Commands;
using WoD.Sdk.Beta.Be.Mediator;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Runs.Controllers;

/// <summary>Exposes runs over HTTP; every caller with the scope reads them, only the operator controls them.</summary>
[ApiController]
[Route(RunRouteConstants.Runs)]
public sealed class RunsController(ISender sender, CallerResolver callers) : ControllerBase
{
    /// <summary>Queues work in a pipeline; operator only.</summary>
    [HttpPost]
    [Authorize(Policy = AccessPolicies.Operator)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRun)]
    public async Task<IActionResult> Start([FromBody] StartRunRequest request, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var command = new StartPipelineRunCommand(request.PipelineId, request.Type, resolvedCaller);
        var result = await sender.SendAsync(command, ct);

        return result.Match<IActionResult>(
            success => Accepted(ApiResponse<RunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Gets the newest runs of each named pipeline, or of every pipeline, newest queued first.</summary>
    /// <param name="pipelineIds">The query's <c>pipelineId</c>, repeated once per pipeline; none reads every one.</param>
    /// <param name="limit">How many runs of each pipeline, 1–200.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> GetAll(
        [FromQuery(Name = RunRouteConstants.PipelineIdParameter)] Guid[] pipelineIds,
        [FromQuery(Name = RunRouteConstants.LimitParameter)] int limit = RunListConstants.DefaultLimit,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RunGetAllQuery(pipelineIds, limit, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<RunModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads one keyset page of a visible source's runs across its pipelines, newest queued first.</summary>
    /// <param name="contentSourceId">The source.</param>
    /// <param name="pipelineId">The pipeline whose runs to keep; none keeps every pipeline of the source.</param>
    /// <param name="isAttentionNeeded"><c>true</c> keeps runs needing attention, <c>false</c> the others.</param>
    /// <param name="from">Keep the runs that finished at or after this ISO-8601 moment.</param>
    /// <param name="to">Keep the runs that finished before this ISO-8601 moment, excluded.</param>
    /// <param name="pageToken">The <c>nextPageToken</c> of the previous page; none reads the first page.</param>
    /// <param name="pageSize">The page size, clamped to 1–100; none takes 30.</param>
    /// <param name="ct">The token that cancels the request.</param>
    [HttpGet("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.Runs)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    [ProducesResponseType<ApiResponse<ContentSourceRunPage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllByContentSource(
        Guid contentSourceId,
        [FromQuery(Name = RunRouteConstants.PipelineIdParameter)] Guid? pipelineId,
        [FromQuery(Name = RunRouteConstants.IsAttentionNeededParameter)] bool? isAttentionNeeded,
        [FromQuery(Name = RunRouteConstants.FromParameter)] DateTimeOffset? from,
        [FromQuery(Name = RunRouteConstants.ToParameter)] DateTimeOffset? to,
        [FromQuery(Name = RunRouteConstants.PageTokenParameter)] string? pageToken,
        [FromQuery(Name = RunRouteConstants.PageSizeParameter)] int? pageSize,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var query = new ContentSourceRunQuery
        {
            PipelineId = pipelineId, IsAttentionNeeded = isAttentionNeeded, From = from, To = to, PageToken = pageToken, PageSize = pageSize,
        };
        var result = await sender.SendAsync(new ContentSourceRunGetAllQuery(contentSourceId, query, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceRunPage>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads a run.</summary>
    [HttpGet("{runId:guid}")]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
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
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Audit(
        Guid runId,
        [FromQuery] int offset = 0,
        [FromQuery] int limit = 100,
        [FromQuery] bool isNewestFirst = false,
        CancellationToken ct = default)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RunAttemptGetAllQuery(runId, offset, limit, isNewestFirst, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<RunAttemptModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads what each step of an authorized run did over all its attempts.</summary>
    [HttpGet("{runId:guid}/" + RunRouteConstants.Steps)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Steps(Guid runId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RunStepGetAllQuery(runId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<RunStepModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Cancels outstanding work without removing its history; operator only.</summary>
    [HttpPost("{runId:guid}/" + RunRouteConstants.Cancel)]
    [Authorize(Policy = AccessPolicies.Operator)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRun)]
    public async Task<IActionResult> Cancel(Guid runId, CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new CancelRunCommand(runId, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<RunModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Pauses or resumes a pipeline; operator only.</summary>
    [HttpPost("/" + RegistrationRouteConstants.Pipelines + "/{pipelineId:guid}/" + RunRouteConstants.Pause)]
    [Authorize(Policy = AccessPolicies.Operator)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesManage)]
    public async Task<IActionResult> Pause(
        Guid pipelineId,
        [FromBody] PausePipelineRequest request,
        CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new SetPipelinePausedCommand(pipelineId, request.IsPaused, resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<PipelineModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Reads every host's lanes.</summary>
    [HttpGet("/" + RunRouteConstants.Hosts)]
    [Authorize(Policy = ScfdScopeConstants.PipelinesRead)]
    public async Task<IActionResult> Hosts([FromQuery] CancellationToken ct)
    {
        var resolvedCaller = await callers.ResolveAsync(User, ct);
        var result = await sender.SendAsync(new RunHostGetAllQuery(resolvedCaller), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<IReadOnlyList<HostHealthModel>>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }

    /// <summary>Sets the reading pace of a source's host, shared by every source on it (operator only).</summary>
    [HttpPut("/" + RegistrationRouteConstants.ContentSources + "/{contentSourceId:guid}/" + ContentSourceRouteConstants.Reading)]
    [Authorize(Policy = AccessPolicies.ManageContentSources)]
    public async Task<IActionResult> SetReadingPace(
        Guid contentSourceId,
        [FromBody] SetReadingPaceRequest request,
        CancellationToken ct)
    {
        var result = await sender.SendAsync(new SetContentSourceReadingPaceCommand(contentSourceId, request.MinDelayMs), ct);

        return result.Match<IActionResult>(
            success => Ok(ApiResponse<ContentSourceHealthModel>.Ok(success.Data)),
            failure => this.ToProblem(failure.Error));
    }
}
