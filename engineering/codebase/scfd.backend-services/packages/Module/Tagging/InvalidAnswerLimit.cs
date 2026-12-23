using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Decides when a post's text has had its last invalid or refused answer, so no queue row asks again.</summary>
/// <remarks>The shared inference log is the count, so a provider, budget or store failure adds nothing to it.</remarks>
internal static class InvalidAnswerLimit
{
    private const int MaxLoggedPerRevision = 1000;

    /// <summary>Whether a claimed row's text has <paramref name="max"/> invalid answers from the models in use.</summary>
    /// <remarks>A row an operator asked for counts from that request; any other counts every answer to the text.</remarks>
    internal static async Task<bool> IsReachedAsync(NpgsqlDataSource dataSource, IServiceProvider services, PostWorkClaim claim, int revision,
        IReadOnlyList<string> models, int? promptVersion, int max, Func<string, bool> isValid, CancellationToken ct)
    {
        if (services.GetService<IInferencesBroker>() is not { } inferences || services.GetService<IPromptsBroker>() is not { } prompts)
            return false;

        // The log names a provider in lowercase, whatever the route's case.
        var versions = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var route in models)
            if (route.Split('/', 2, StringSplitOptions.TrimEntries) is [var provider, var model]
                && await prompts.ResolveAsync(claim.Kind, model, promptVersion, cancellationToken: ct) is Result<PromptModel>.Success { Value: var prompt })
                versions[$"{provider}/{model}"] = prompt.Version;

        DateTimeOffset? since = claim is { RunId: null, IsExplicit: false } ? null
            : await PostgresPostWorkRepository.ReadRequestedAtAsync(dataSource, claim, ct);
        int invalid = 0;
        foreach (int asked in await PostgresPostTagsRepository.ListSameContentRevisionsAsync(dataSource, claim.PostId, revision,
                     isPriced: claim.Kind == PostExtractionConstants.ListingUseCase, ct))
        {
            var logged = (await inferences.ListAsync(new InferenceQuery
            {
                UseCase = claim.Kind, Subject = $"{PostTagsConstants.SubjectPrefix}{claim.PostId:D}@{asked}", FromUtc = since, Limit = MaxLoggedPerRevision,
            }, ct)).ValueOrThrow();
            invalid += logged.Count(answer => answer.EvalRunId is null
                && versions.TryGetValue($"{answer.Provider}/{answer.Model}", out int version) && version == answer.PromptVersion
                && IsInvalid(answer, isValid));

            if (invalid >= max)
                return true;
        }

        return false;
    }

    /// <summary>Whether the model answered and the answer is of no use: refused, off the schema, empty or unreadable.</summary>
    private static bool IsInvalid(InferenceModel answer, Func<string, bool> isValid) => answer switch
    {
        { Outcome: AiOutcome.SchemaInvalid or AiOutcome.Refused } => true,
        { Outcome: AiOutcome.Failed, ErrorKind: AiErrorKind.InvalidResponse } => true,
        { Outcome: AiOutcome.Succeeded, Output: { } output } => !isValid(output),
        _ => false,
    };
}
