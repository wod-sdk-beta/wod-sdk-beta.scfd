using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Decides which routes a post's text may still ask after invalid or refused answers; none ends its row.</summary>
/// <remarks>The shared inference log is the count, so a provider, budget or store failure adds nothing to it.</remarks>
internal static class InvalidAnswerLimit
{
    private const int MaxLoggedPerRevision = 1000;

    /// <summary>Gets the routes a claimed row's text may ask: all, then those with no invalid answer to it.</summary>
    /// <remarks>A row an operator asked for counts from that request; any other counts every answer to the text.</remarks>
    /// <param name="dataSource">The module's data source.</param>
    /// <param name="services">The host's services; without the inference log every route stays.</param>
    /// <param name="claim">The claimed row.</param>
    /// <param name="revision">The post's revision that holds the text.</param>
    /// <param name="models">The configured routes.</param>
    /// <param name="promptVersion">The pinned prompt version, if any.</param>
    /// <param name="max">The number of invalid answers, over all routes, from which a route with one is asked no more.</param>
    /// <param name="isValid">Whether the pass can read an answer.</param>
    /// <param name="ct">The token that cancels the reads.</param>
    /// <returns>The routes in their order; null once the text is given up.</returns>
    internal static async Task<IReadOnlyList<string>?> GetOpenRoutesAsync(
        NpgsqlDataSource dataSource,
        IServiceProvider services,
        PostWorkClaim claim,
        int revision,
        IReadOnlyList<string> models,
        int? promptVersion,
        int max,
        Func<string, bool> isValid,
        CancellationToken ct)
    {
        if (services.GetService<IInferencesBroker>() is not { } inferences || services.GetService<IPromptsBroker>() is not { } prompts)
            return models;

        // The log names a provider in lowercase, whatever the route's case.
        var versions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var route in models)
            if (route.Split('/', 2, StringSplitOptions.TrimEntries) is [var provider, var model]
                && await prompts.ResolveAsync(claim.Kind, model, promptVersion, cancellationToken: ct) is Result<PromptModel>.Success { Value: var prompt })
                versions[$"{provider}/{model}"] = prompt.Version;

        DateTimeOffset? since = claim is { RunId: null, IsExplicit: false } ? null
            : await PostgresPostWorkRepository.ReadRequestedAtAsync(dataSource, claim, ct);
        int invalid = 0;
        var refuted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (int asked in await PostgresPostTagsRepository.GetSameContentRevisionsAsync(dataSource, claim.PostId, revision,
                     isPriced: claim.Kind == PostExtractionConstants.ListingUseCase, ct))
        {
            var logged = (await inferences.ListAsync(new InferenceQuery
            {
                UseCase = claim.Kind, Subject = $"{PostTagsConstants.SubjectPrefix}{claim.PostId:D}@{asked}", FromUtc = since, Limit = MaxLoggedPerRevision,
            }, ct)).ValueOrThrow();
            foreach (var answer in logged.Where(answer => answer.EvalRunId is null && IsInvalid(answer, isValid)))
            {
                string key = $"{answer.Provider}/{answer.Model}";
                if (!versions.TryGetValue(key, out int version) || version != answer.PromptVersion)
                    continue;

                invalid++;
                refuted.Add(key);
            }
        }

        if (invalid < max)
            return models;

        // A route with no prompt never answers, so it keeps no text waiting.
        var open = models.Where(route => KeyOf(route) is var key && versions.ContainsKey(key) && !refuted.Contains(key)).ToList();
        return open.Count == 0 ? null : open;
    }

    /// <summary>Returns a route as the log names it: <c>{provider}/{model}</c>, without spaces around the parts.</summary>
    private static string KeyOf(string route)
    {
        return string.Join('/', route.Split('/', 2, StringSplitOptions.TrimEntries));
    }

    /// <summary>Whether the model answered and the answer is of no use: refused, off the schema, empty or unreadable.</summary>
    private static bool IsInvalid(InferenceModel answer, Func<string, bool> isValid)
    {
        return answer switch
        {
            { Outcome: AiOutcome.SchemaInvalid or AiOutcome.Refused } => true,
            { Outcome: AiOutcome.Failed, ErrorKind: AiErrorKind.InvalidResponse } => true,
            { Outcome: AiOutcome.Succeeded, Output: { } output } => !isValid(output),
            _ => false,
        };
    }
}
