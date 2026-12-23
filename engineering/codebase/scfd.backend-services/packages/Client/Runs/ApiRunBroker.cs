using WoD.Sdk.Beta.Be.Foundation.Errors;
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
    private const string Runs = "api/runs";

    /// <inheritdoc />
    public Task<Result<RunModel>> StartAsync(Guid pipelineId, WorkType kind = WorkType.Capture, CancellationToken cancellationToken = default) =>
        !Enum.IsDefined(kind) ? Task.FromResult(Result<RunModel>.Fail(AppErrorFactory.Validation("Unknown work kind.")))
            : ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Post, Runs, new { PipelineId = pipelineId, Type = kind }, cancellationToken);

    /// <inheritdoc />
    public Task<Result<RunModel>> GetAsync(Guid runId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Get, $"{Runs}/{runId}", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<RunModel>>> ListAsync(IReadOnlyCollection<Guid> pipelineIds, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pipelineIds);

        Guid[] named = [.. pipelineIds.Distinct()];

        // Refused before sending: far over the bound, the query outgrows the request line before the service can answer.
        if (RunErrors.ListInvalid(named.Length, limit) is { } invalid)
            return Task.FromResult(Result<IReadOnlyList<RunModel>>.Fail(invalid));

        string query = string.Concat(named.Select(id => $"pipelineId={id:D}&"));

        return ScfdDataHttp.SendAsync<IReadOnlyList<RunModel>>(http, HttpMethod.Get, $"{Runs}?{query}limit={limit}", null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<ContentSourceRunPage>> ListByContentSourceAsync(Guid contentSourceId, ContentSourceRunQuery query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var parameters = new List<string>(6);
        if (query.PipelineId is { } pipelineId)
            parameters.Add($"pipelineId={pipelineId:D}");
        if (query.IsAttentionNeeded is { } isAttentionNeeded)
            parameters.Add(isAttentionNeeded ? "isAttentionNeeded=true" : "isAttentionNeeded=false");
        // ISO-8601 in UTC, the exact instant: the route binds it back to the same moment.
        if (query.From is { } from)
            parameters.Add("from=" + Uri.EscapeDataString(from.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
        if (query.To is { } to)
            parameters.Add("to=" + Uri.EscapeDataString(to.UtcDateTime.ToString("O", System.Globalization.CultureInfo.InvariantCulture)));
        if (!string.IsNullOrWhiteSpace(query.PageToken))
            parameters.Add("pageToken=" + Uri.EscapeDataString(query.PageToken));
        if (query.PageSize is { } pageSize)
            parameters.Add("pageSize=" + pageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));

        string path = $"{RegistrationRouteConstants.ContentSources}/{contentSourceId:D}/{ContentSourceRouteConstants.Runs}";

        return ScfdDataHttp.SendAsync<ContentSourceRunPage>(http, HttpMethod.Get,
            parameters.Count == 0 ? path : path + "?" + string.Join('&', parameters), null, cancellationToken);
    }

    /// <inheritdoc />
    public Task<Result<RunModel>> CancelAsync(Guid runId, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<RunModel>(http, HttpMethod.Post, $"{Runs}/{runId}/cancel", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PipelineModel>> SetPausedAsync(Guid pipelineId, bool isPaused, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<PipelineModel>(http, HttpMethod.Post, $"api/pipelines/{pipelineId}/pause", new { IsPaused = isPaused }, cancellationToken);

    /// <inheritdoc />
    public Task<Result<IReadOnlyList<HostHealthModel>>> HostsAsync(CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<IReadOnlyList<HostHealthModel>>(http, HttpMethod.Get, $"api/hosts", null, cancellationToken);

    /// <inheritdoc />
    public Task<Result<ContentSourceHealthModel>> SetReadingPaceAsync(Guid contentSourceId, int minDelayMs, CancellationToken cancellationToken = default) =>
        ScfdDataHttp.SendAsync<ContentSourceHealthModel>(http, HttpMethod.Put,
            $"{RegistrationRouteConstants.ContentSources}/{contentSourceId}/{ContentSourceRouteConstants.Reading}", new { MinDelayMs = minDelayMs }, cancellationToken);
}
