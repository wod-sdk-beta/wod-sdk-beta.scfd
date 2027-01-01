using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Client.Runs;

/// <summary>Controls durable runs through the same service contract as the in-process module.</summary>
internal sealed class ApiRunBroker(HttpClient http) : IRunBroker
{
    /// <inheritdoc />
    public Task<Result<RunModel>> StartAsync(
        Guid pipelineId,
        WorkType kind = WorkType.Capture,
        CancellationToken cancellationToken = default)
    {
        return !Enum.IsDefined(kind) ? Task.FromResult(Result<RunModel>.Fail(RunErrors.WorkKindUnknown()))
            : ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Post, RunRouteConstants.Runs,
                new StartRunRequest { PipelineId = pipelineId, Type = kind }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Get, $"{RunRouteConstants.Runs}/{runId}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<RunModel>>> GetAllAsync(
        IReadOnlyCollection<Guid> pipelineIds,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pipelineIds);

        Guid[] named = [.. pipelineIds.Distinct()];

        // Refused before sending: far over the bound, the query outgrows the request line before the service can answer.
        if (RunErrors.ListInvalid(named.Length, limit) is { } invalid)
            return Task.FromResult(Result<IReadOnlyList<RunModel>>.Fail(invalid));

        string query = string.Concat(named.Select(id => $"{RunRouteConstants.PipelineIdParameter}={id:D}&"));

        return ScfdDataHttp.SendAsync<IReadOnlyList<RunModel>>(http, HttpMethod.Get, $"{RunRouteConstants.Runs}?{query}{RunRouteConstants.LimitParameter}={limit}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceRunPage>> GetAllByContentSourceAsync(
        Guid contentSourceId,
        ContentSourceRunQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var parameters = new List<string>(6);
        if (query.PipelineId is { } pipelineId)
            parameters.Add($"{RunRouteConstants.PipelineIdParameter}={pipelineId:D}");
        if (query.IsAttentionNeeded is { } isAttentionNeeded)
            parameters.Add(RunRouteConstants.IsAttentionNeededParameter + (isAttentionNeeded ? "=true" : "=false"));
        // ISO-8601 in UTC, the exact instant: the route binds it back to the same moment.
        if (query.From is { } from)
            parameters.Add(RunRouteConstants.FromParameter + "=" + Uri.EscapeDataString(from.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
        if (query.To is { } to)
            parameters.Add(RunRouteConstants.ToParameter + "=" + Uri.EscapeDataString(to.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
        if (!string.IsNullOrWhiteSpace(query.PageToken))
            parameters.Add(RunRouteConstants.PageTokenParameter + "=" + Uri.EscapeDataString(query.PageToken));
        if (query.PageSize is { } pageSize)
            parameters.Add(RunRouteConstants.PageSizeParameter + "=" + pageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));

        string path = $"{RegistrationRouteConstants.ContentSources}/{contentSourceId:D}/{ContentSourceRouteConstants.Runs}";

        return ScfdDataHttp.SendAsync<ContentSourceRunPage>(http, HttpMethod.Get,
            parameters.Count == 0 ? path : path + "?" + string.Join('&', parameters), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<RunStepModel>>> GetAllStepsAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<RunStepModel>>(http, HttpMethod.Get,
            $"{RunRouteConstants.Runs}/{runId}/{RunRouteConstants.Steps}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Post, $"{RunRouteConstants.Runs}/{runId}/{RunRouteConstants.Cancel}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<PipelineModel>> SetPausedAsync(
        Guid pipelineId,
        bool isPaused,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<PipelineModel>(http, HttpMethod.Post, $"{RegistrationRouteConstants.Pipelines}/{pipelineId}/{RunRouteConstants.Pause}",
            new PausePipelineRequest { IsPaused = isPaused }, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<IReadOnlyList<HostHealthModel>>(http, HttpMethod.Get, RunRouteConstants.Hosts, null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(
        Guid contentSourceId,
        int minDelayMs,
        CancellationToken cancellationToken = default)
    {
        return ScfdDataHttp.SendAsync<ContentSourceHealthModel>(http, HttpMethod.Put,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.Reading}", new SetReadingPaceRequest { MinDelayMs = minDelayMs }, cancellationToken);
    }
}
