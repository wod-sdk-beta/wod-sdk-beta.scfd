using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads one source's Overview tab summary over the source's pipelines.</summary>
internal sealed partial class ModuleContentSourceOverviewBroker
{

    /// <inheritdoc />
    public async Task<Result<ContentSourceSummaryModel>> GetSummaryAsync(Guid contentSourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetContentSourceAsync(contentSourceId, cancellationToken) is not Result<ContentSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var listed })
            return Result<ContentSourceSummaryModel>.Fail(RegistrationErrors.ContentSourceNotFound(contentSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));
        if (ContentSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
            return Result<ContentSourceSummaryModel>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        var descriptor = PipelineStages.Describe(adapter, source);
        // Pipelines list oldest first, the overview's section order.
        var pipelines = listed.Where(pipeline => pipeline.ContentSourceId == source.Id).ToList();
        Guid[] ids = [.. pipelines.Select(pipeline => pipeline.Id)];
        var now = time.GetUtcNow();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var stageRuns = await PostgresContentSourceOverviewReadRepository.StageRunsAsync(connection, ids, cancellationToken);
        var counts = await PostgresContentSourceOverviewReadRepository.SectionCountsAsync(connection, ids, cancellationToken);
        var runs = await PostgresContentSourceOverviewReadRepository.SummaryRunsAsync(connection, ids, now, cancellationToken);
        var days = await PostgresContentSourceOverviewReadRepository.SummaryDaysAsync(connection, source, ids, now, cancellationToken);
        var hosts = await PostgresContentSourceOverviewReadRepository.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostgresContentSourceOverviewReadRepository.ReadRefusalsAsync(connection, [source.Id], cancellationToken);
        var health = ContentSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey), refusals.GetValueOrDefault(source.Id), now);

        var sections = new List<ContentSourceSummarySectionModel>();
        bool isAvailable = eligible.Contains(source.Id);
        foreach (var pipeline in pipelines)
        {
            var (pending, failed, subscribers) = counts.GetValueOrDefault(pipeline.Id);
            var stages = SectionStages(adapter, source, descriptor, pipeline, stageRuns, (pending, failed), now)
                .Select(stage => ContentSourceAvailabilityRules.Limit(stage, isAvailable)).ToList();

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new ContentSourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name ?? source.Key ?? string.Empty, Url = url,
                Subscribers = subscribers, Stages = stages,
            });
        }

        return Result<ContentSourceSummaryModel>.Ok(new ContentSourceSummaryModel
        {
            ContentSourceId = source.Id,
            Sections = sections,
            Attention = ContentSourceSummaryRules.Attention(sections, health, runs.LastSuccessful, runs.NeedingAttention, runs.LastNeedingAttentionAt, now),
            Days = days,
        });
    }

    /// <summary>Builds a section's stages from the stage runs, in the console order.</summary>
    /// <param name="adapter">The adapter serving the source, or null.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The adapter's descriptor (<see cref="PipelineStages.Describe"/>).</param>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stageRuns">Each stage's newest finished and active run.</param>
    /// <param name="backlog">The section's Post FollowUp Capture backlog; none when only the stage matters.</param>
    /// <param name="now">The clock's time.</param>
    private static List<ContentSourceStageSummaryModel> SectionStages(ISourceAdapter? adapter, ContentSourceModel source, AdapterDescriptor descriptor,
        PipelineModel pipeline, IReadOnlyDictionary<(Guid Pipeline, WorkType Stage, bool IsActive), ContentSourcePostFollowUpCaptureModel> stageRuns,
        (long Pending, long Failed)? backlog, DateTimeOffset now)
    {
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);

        return [.. PipelineStageKinds.All
            .Where(kind => PipelineStages.IsAvailable(pipeline, source, descriptor, catalog, kind) && !ContentSourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => ContentSourceSummaryRules.Stage(pipeline, kind, stageRuns.GetValueOrDefault((pipeline.Id, kind, false)),
                stageRuns.GetValueOrDefault((pipeline.Id, kind, true)), backlog?.Pending, backlog?.Failed, now))];
    }

}
