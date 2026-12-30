using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Represents one wait's result: the last route's run, none without a prompt, and what every call cost.</summary>
internal sealed record ModelRoutesResult(AiRunModel? Run, long CostMicroUsd);

/// <summary>Asks a post's model routes in order until one answers; a wait pays each for one answer at most.</summary>
internal static class ModelRoutes
{
    /// <summary>Asks the routes one by one; an answer from the log is free and one the pass refuses is asked anew.</summary>
    /// <param name="runner">The shared AI runner.</param>
    /// <param name="request">The call; its models are set per route.</param>
    /// <param name="routes">The routes to try, in order.</param>
    /// <param name="isValid">Whether the pass can read an answer.</param>
    /// <param name="renewAsync">Renews the row's lease before a further route; false ends the wait.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<ModelRoutesResult> AskAsync(
        IAiRunner runner,
        AiRunRequest request,
        IReadOnlyList<string> routes,
        Func<string, bool> isValid,
        Func<Task<bool>> renewAsync,
        CancellationToken ct)
    {
        AiRunModel? last = null;
        long cost = 0;
        foreach (var route in routes)
        {
            if (last is not null && !await renewAsync())
                break;

            var asked = request with { Models = [route] };
            var response = await runner.RunAsync(asked, ct);
            if (response is Result<AiRunModel>.Success { Value: { FromCache: true, Output: { } logged } } && !isValid(logged))
                response = await runner.RunAsync(asked with { Fresh = true }, ct);
            // A route whose model has no prompt answers nothing; the next one may have it.
            if (response is not Result<AiRunModel>.Success { Value: var run })
                continue;

            last = run;
            cost += run.FromCache ? 0 : run.CostMicroUsd;

            if (run.Outcome == AiOutcome.Succeeded)
                break;
        }

        return new(last, cost);
    }
}
