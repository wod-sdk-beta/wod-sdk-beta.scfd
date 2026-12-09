using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;

/// <summary>Reads one source's Overview tab summary over the source's pipelines: four queries whatever their number, plus
/// the two host-health reads the overview shares.</summary>
internal sealed partial class ModulePostSourceOverviewBroker
{

    /// <inheritdoc />
    public async Task<Result<PostSourceSummaryModel>> GetSummaryAsync(Guid postSourceId, CancellationToken cancellationToken = default)
    {
        if (await registry.GetPostSourceAsync(postSourceId, cancellationToken) is not Result<PostSourceModel>.Success { Value: var source }
            || await registry.ListPipelinesAsync(cancellationToken) is not Result<IReadOnlyList<PipelineModel>>.Success { Value: var listed })
            return Result<PostSourceSummaryModel>.Fail(RegistrationErrors.PostSourceNotFound(postSourceId));

        var adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));
        if (PostSourceAddress.Resolve(source, adapter?.Describe(source)) is not { } address)
            return Result<PostSourceSummaryModel>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        var descriptor = PipelineStages.Describe(adapter, source);
        // Pipelines list oldest first, the overview's section order.
        var pipelines = listed.Where(pipeline => pipeline.PostSourceId == source.Id).ToList();
        Guid[] ids = [.. pipelines.Select(pipeline => pipeline.Id)];
        var now = time.GetUtcNow();

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        var stageRuns = await PostgresPostSourceOverviewReadRepository.StageRunsAsync(connection, ids, cancellationToken);
        var counts = await PostgresPostSourceOverviewReadRepository.SectionCountsAsync(connection, ids, cancellationToken);
        var runs = await PostgresPostSourceOverviewReadRepository.SummaryRunsAsync(connection, ids, now, cancellationToken);
        var days = await PostgresPostSourceOverviewReadRepository.SummaryDaysAsync(connection, source, ids, now, cancellationToken);
        var hosts = await PostgresPostSourceOverviewReadRepository.ReadHostsAsync(connection, [address.HostKey], cancellationToken);
        var refusals = await PostgresPostSourceOverviewReadRepository.ReadRefusalsAsync(connection, [source.Id], cancellationToken);
        var health = PostSourceOverviewRules.Health(address.HostKey, hosts.GetValueOrDefault(address.HostKey), refusals.GetValueOrDefault(source.Id), now);

        var sections = new List<PostSourceSummarySectionModel>();
        foreach (var pipeline in pipelines)
        {
            var (pending, failed, subscribers) = counts.GetValueOrDefault(pipeline.Id);
            var stages = SectionStages(adapter, source, descriptor, pipeline, stageRuns, (pending, failed), now);

            if (stages.Count == 0)
                continue;

            var url = string.IsNullOrWhiteSpace(pipeline.Scope.Url) ? null : pipeline.Scope.Url;
            sections.Add(new PostSourceSummarySectionModel
            {
                PipelineId = pipeline.Id, Name = pipeline.Name ?? url ?? source.Name ?? source.Key ?? string.Empty, Url = url,
                Subscribers = subscribers, Stages = stages,
            });
        }

        return Result<PostSourceSummaryModel>.Ok(new PostSourceSummaryModel
        {
            PostSourceId = source.Id,
            Sections = sections,
            Attention = PostSourceSummaryRules.Attention(sections, health, runs.LastSuccessful, runs.NeedingAttention, runs.LastNeedingAttentionAt, now),
            Days = days,
        });
    }

    /// <summary>Builds a section's available stages from <see cref="PostgresPostSourceOverviewReadRepository.StageRunsAsync"/>'s runs, in the console order. The
    /// summary's sections and the overview's state share it, so a failed stage means the same in both.</summary>
    /// <param name="adapter">The adapter serving the source, or null.</param>
    /// <param name="source">The section's source.</param>
    /// <param name="descriptor">The adapter's descriptor (<see cref="PipelineStages.Describe"/>).</param>
    /// <param name="pipeline">The section's pipeline.</param>
    /// <param name="stageRuns">Each stage's newest finished and active run.</param>
    /// <param name="backlog">The section's Post FollowUp Capture backlog, queued and failed; none where only the stage's state matters.</param>
    /// <param name="now">The clock's time.</param>
    private static List<PostSourceStageSummaryModel> SectionStages(ISourceAdapter? adapter, PostSourceModel source, AdapterDescriptor descriptor,
        PipelineModel pipeline, IReadOnlyDictionary<(Guid Pipeline, WorkType Stage, bool IsActive), PostSourcePostFollowUpCaptureModel> stageRuns,
        (long Pending, long Failed)? backlog, DateTimeOffset now)
    {
        var catalog = RunPlanner.DiscoverySection(adapter, source, pipeline.Scope);

        return [.. PipelineStageKinds.All
            .Where(kind => PipelineStages.IsAvailable(pipeline, source, descriptor, catalog, kind) && !PostSourceSummaryRules.IsDisabled(pipeline, kind))
            .Select(kind => PostSourceSummaryRules.Stage(pipeline, kind, stageRuns.GetValueOrDefault((pipeline.Id, kind, false)),
                stageRuns.GetValueOrDefault((pipeline.Id, kind, true)), backlog?.Pending, backlog?.Failed, now))];
    }

}
