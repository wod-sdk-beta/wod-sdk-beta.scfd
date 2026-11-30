using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Budget;
using WoW.Two.Sdk.Beta.Be.Harvest.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Harvest.Search;

namespace WoW.Two.Sdk.Beta.Be.Harvest.Module.Search;

internal sealed record AiSearchOrder(IReadOnlyList<SearchMatch> Matches, AiRankingPrompt? Prompt, int Batches);

internal sealed record AiRankingPrompt(PostSearchModel Model, string ContentHash);

internal sealed record AiRankingConfiguration(string? OutputSchema, IReadOnlyList<AiRankingPrompt> Prompts);

internal sealed class PostSearchAi(IServiceProvider services, IServiceScopeFactory scopes, IProcessingBudget budget,
    IOptions<PostSearchOptions> options)
{
    private const int BatchSize = 32;
    private const int ConcurrentBatches = 4;

    internal async Task<Result<AiRankingConfiguration>> ReadRankingConfigurationAsync(CancellationToken ct)
    {
        var prompts = ConfiguredPrompts();
        if (prompts is null || await prompts.GetUseCaseAsync(PostSearchPrompt.RankUseCase, ct)
            is not Result<UseCaseModel>.Success { Value: { KeepOutputs: false } useCase })
            return Result<AiRankingConfiguration>.Fail(AppErrorFactory.ExternalUnavailable("AI search is not configured."));

        if (await budget.ReadAsync(ct) is { State: BudgetState.Hard })
            return Result<AiRankingConfiguration>.Fail(AppErrorFactory.ExternalUnavailable("The model budget is exhausted."));

        var versions = new List<AiRankingPrompt>(useCase.Route.Count);
        foreach (var route in useCase.Route)
        {
            int separator = route.IndexOf('/');
            if (separator < 1)
                return Result<AiRankingConfiguration>.Ok(new(null, []));

            var provider = route[..separator].Trim().ToLowerInvariant();
            var model = route[(separator + 1)..].Trim();
            if (provider.Length == 0 || model.Length == 0 || await prompts.ResolveAsync(useCase.Key, model, cancellationToken: ct)
                is not Result<PromptModel>.Success { Value: var prompt })
                return Result<AiRankingConfiguration>.Ok(new(null, []));

            versions.Add(new(new("rerank", provider, model, prompt.Version), prompt.ContentHash));
        }

        return Result<AiRankingConfiguration>.Ok(new(useCase.OutputSchema, versions));
    }

    internal async Task<AiSearchOrder?> RankAsync(PostSearchCriteria query, IReadOnlyList<SearchMatch> matches,
        IReadOnlyList<SearchEvidence> evidence, CancellationToken ct)
    {
        var eligible = evidence.Where(item => item.Hit is not null).ToArray();

        if (eligible.Length == 0)
            return new([], null, 0);

        var batches = eligible.Chunk(BatchSize).ToArray();
        var scores = new double[eligible.Length];
        var first = await ScoreAsync(services, query, batches[0], pinnedPrompt: null, ct);

        if (first is null)
            return null;

        first.Value.Scores.CopyTo(scores, 0);

        // Separate scopes give concurrent requests separate AI database contexts. Every batch uses the same rubric and model.
        int failed = 0;
        await Parallel.ForEachAsync(Enumerable.Range(1, batches.Length - 1),
            new ParallelOptions { MaxDegreeOfParallelism = ConcurrentBatches, CancellationToken = ct }, async (index, token) =>
            {
                if (Volatile.Read(ref failed) != 0)
                    return;

                await using var scope = scopes.CreateAsyncScope();
                var batch = await ScoreAsync(scope.ServiceProvider, query, batches[index], first.Value.Prompt, token);
                if (batch is null)
                    Interlocked.Exchange(ref failed, 1);
                else
                    batch.Value.Scores.CopyTo(scores, index * BatchSize);
            });

        if (failed != 0)
            return null;

        var ranked = eligible.Select((item, i) => matches[item.Position - 1] with { Closeness = scores[i] })
            .Where(match => match.Closeness > 0)
            .OrderByDescending(match => match.Closeness)
            .ToArray();
        return new(ranked, first.Value.Prompt, batches.Length);
    }

    internal async Task<PostSearchAnswer?> AnswerAsync(PostSearchCriteria query, IReadOnlyList<PostSearchHit> hits, CancellationToken ct)
    {
        if (hits.Count == 0)
            return new([], [], null);
        if (ConfiguredPrompts() is not { } prompts || await prompts.GetUseCaseAsync(PostSearchPrompt.UseCase, ct)
            is not Result<UseCaseModel>.Success { Value.KeepOutputs: false } || await budget.ReadAsync(ct) is { State: BudgetState.Hard })
            return null;

        var evidence = hits.Take(PostSearchPrompt.MaxEvidence).ToArray();
        var response = await services.GetRequiredService<IAiRunner>().RunAsync(
            Request(query, PostSearchPrompt.UseCase, evidence, null), ct);

        if (response is not Result<AiRunModel>.Success { Value: { Outcome: AiOutcome.Succeeded, Output: { } output } run }
            || PostSearchPrompt.Claims(output, evidence.Length) is not { } claims)
            return null;

        return new(claims, evidence, new("answer", run.Final.Provider, run.Final.Model, run.Final.PromptVersion));
    }

    private async Task<(double[] Scores, AiRankingPrompt Prompt)?> ScoreAsync(IServiceProvider scope, PostSearchCriteria query,
        IReadOnlyList<SearchEvidence> evidence, AiRankingPrompt? pinnedPrompt, CancellationToken ct)
    {
        if (await budget.ReadAsync(ct) is { State: BudgetState.Hard })
            return null;

        var hits = evidence.Select(item => item.Hit!).ToArray();
        var response = await scope.GetRequiredService<IAiRunner>().RunAsync(
            Request(query, PostSearchPrompt.RankUseCase, hits, pinnedPrompt?.Model), ct);

        if (response is not Result<AiRunModel>.Success { Value: { Outcome: AiOutcome.Succeeded, Output: { } output } run }
            || PostSearchPrompt.Scores(output, hits.Length) is not { } scores)
            return null;

        var actual = new AiRankingPrompt(new("rerank", run.Final.Provider, run.Final.Model, run.Final.PromptVersion), run.Final.PromptHash);
        return pinnedPrompt is null || actual == pinnedPrompt ? (scores, actual) : null;
    }

    private IPromptsBroker? ConfiguredPrompts() => options.Value.AnswersEnabled && services.GetService<IAiRunner>() is not null
        ? services.GetService<IPromptsBroker>() : null;

    private static AiRunRequest Request(PostSearchCriteria query, string useCase, IReadOnlyList<PostSearchHit> hits,
        PostSearchModel? model) => new()
    {
        UseCase = useCase,
        Scope = $"container:{query.ContainerId:D}",
        Version = model?.PromptVersion,
        Models = model is null ? null : [$"{model.Provider}/{model.Model}"],
        Variables = new Dictionary<string, string?>
        {
            ["question"] = PhoneScrub.Apply(query.SearchText),
            ["evidence"] = PostSearchPrompt.Evidence(hits, compact: useCase == PostSearchPrompt.RankUseCase),
        },
    };
}
