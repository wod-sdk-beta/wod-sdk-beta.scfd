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

    /// <summary>Whether a claimed row's text has <paramref name="max"/> invalid answers under the prompt in use.</summary>
    /// <remarks>A row an operator asked for counts from its queue time; any other counts since the text changed.</remarks>
    internal static async Task<bool> IsReachedAsync(NpgsqlDataSource dataSource, IServiceProvider services, PostWorkClaim claim, int revision,
        IReadOnlyList<string> models, int? promptVersion, int max, Func<string, bool> isValid, CancellationToken ct)
    {
        if (services.GetService<IInferencesBroker>() is not { } inferences || services.GetService<IPromptsBroker>() is not { } prompts)
            return false;

        var versions = new HashSet<int>();
        foreach (var model in models)
            if (await prompts.ResolveAsync(claim.Kind, model[(model.IndexOf('/') + 1)..], promptVersion, cancellationToken: ct)
                    is Result<PromptModel>.Success { Value: var prompt })
                versions.Add(prompt.Version);

        DateTimeOffset? since = claim is { RunId: null, IsExplicit: false } ? null : claim.QueuedAt;
        int first = await PostgresPostTagsRepository.ReadContentRevisionAsync(dataSource, claim.PostId, revision,
            isPriced: claim.Kind == PostExtractionConstants.ListingUseCase, ct);
        int invalid = 0;
        for (int asked = revision; asked >= first && invalid < max; asked--)
        {
            var logged = (await inferences.ListAsync(new InferenceQuery
            {
                UseCase = claim.Kind, Subject = $"{PostTagsConstants.SubjectPrefix}{claim.PostId:D}@{asked}", FromUtc = since, Limit = MaxLoggedPerRevision,
            }, ct)).ValueOrThrow();
            invalid += logged.Count(answer => answer.EvalRunId is null && versions.Contains(answer.PromptVersion)
                && (answer.Outcome is AiOutcome.SchemaInvalid or AiOutcome.Refused || answer is { Outcome: AiOutcome.Succeeded, Output: { } output } && !isValid(output)));
        }

        return invalid >= max;
    }
}
