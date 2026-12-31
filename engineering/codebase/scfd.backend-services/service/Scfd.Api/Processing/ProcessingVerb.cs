using System.Text.Json;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Text;
using WoD.Sdk.Beta.Be.Ai.Budgets;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

namespace Scfd.Api.Processing;

/// <summary>Operates the AI passes from the host: re-runs, eval sets and the spend guard's reading.</summary>
/// <remarks>Described in <c>engineering/development/ai-operations.md</c>.</remarks>
public static class ProcessingVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "processing";

    private const string Usage = """
        Usage: processing rerun (--posts <id,id> | --sources <id,id> | --all-sources) [--use-case <post-tags,extract-event,extract-listing>]
                                [--since <date>] [--prompt-before <version>] [--dry-run] [--by <actor>]
               processing status [--run <id>]
               processing budget
               processing eval-set --set <key> --use-case <use case> [--sources <id,id>] [--sample <n>] [--seed <n>]
                                   [--expected empty|current] [--since <date>] [--score-fields <a,b>] [--note <text>]
        """;

    /// <summary>Runs one sub-command against the built internal host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb name.</param>
    /// <param name="output">Standard output for one JSON line.</param>
    /// <param name="error">Standard error for usage or a sanitized diagnostic.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>Zero on success, one for a refusal, and two for invalid arguments.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (arguments.Count == 0 || !VerbArguments.TryOptions(arguments.Skip(1).ToArray(), out var options))
            return await UsageAsync(error);

        await using var scope = services.CreateAsyncScope();
        var reprocessing = scope.ServiceProvider.GetRequiredService<IPostReprocessingBroker>();

        return arguments[0] switch
        {
            "rerun" => await RerunAsync(scope.ServiceProvider, reprocessing, options, output, error, ct),
            "status" => await StatusAsync(scope.ServiceProvider, reprocessing, options, output, error, ct),
            "budget" => await BudgetAsync(scope.ServiceProvider, options, output, error, ct),
            "eval-set" => await EvalSetAsync(scope.ServiceProvider, reprocessing, options, output, error, ct),
            _ => await UsageAsync(error),
        };
    }

    private static async Task<int> RerunAsync(
        IServiceProvider services,
        IPostReprocessingBroker reprocessing,
        IReadOnlyDictionary<string, string?> options,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (!VerbArguments.HasOnly(options, "posts", "sources", "all-sources", "use-case", "since", "prompt-before", "dry-run", "by")
            || !VerbArguments.TryIds(options, "posts", out var posts) || !VerbArguments.TryIds(options, "sources", out var sources)
            || !VerbArguments.TrySince(options, out var since) || !TryOptionalInt(options, "prompt-before", out var before))
            return await UsageAsync(error);

        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var result = await reprocessing.RerunAsync(new PostRerunRequest
        {
            PostIds = posts, ContentSourceIds = sources, ShouldIncludeAllContentSources = options.ContainsKey("all-sources"),
            UseCases = VerbArguments.Words(options, "use-case"), SinceUtc = since, PromptBefore = before,
            IsDryRun = options.ContainsKey("dry-run"),
            // Only a note on the row, so a long one is cut; the API refuses it instead.
            RequestedBy = TextExtensions.Cut((options.GetValueOrDefault("by") ?? "verb").Trim(), PostReprocessingConstants.MaxRequestedByLength),
        }, ct);

        if (result is not Result<PostRerunModel>.Success { Value: var run })
            return await VerbArguments.RefusedAsync(error, result);

        await output.WriteLineAsync(JsonSerializer.Serialize(run, JsonOptionsConstants.Default));

        return 0;
    }

    private static async Task<int> StatusAsync(
        IServiceProvider services,
        IPostReprocessingBroker reprocessing,
        IReadOnlyDictionary<string, string?> options,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (!VerbArguments.HasOnly(options, "run"))
            return await UsageAsync(error);

        if (!options.TryGetValue("run", out var run))
        {
            if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
                return 1;

            await output.WriteLineAsync(JsonSerializer.Serialize(await reprocessing.GetStatusAsync(ct), JsonOptionsConstants.Default));

            return 0;
        }

        if (!Guid.TryParseExact(run, "D", out var runId))
            return await UsageAsync(error);

        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var result = await reprocessing.GetRunAsync(runId, ct);

        if (result is not Result<PostRerunStatusModel>.Success { Value: var status })
            return await VerbArguments.RefusedAsync(error, result);

        await output.WriteLineAsync(JsonSerializer.Serialize(status, JsonOptionsConstants.Default));

        return 0;
    }

    private static async Task<int> BudgetAsync(
        IServiceProvider services,
        IReadOnlyDictionary<string, string?> options,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (!VerbArguments.HasOnly(options))
            return await UsageAsync(error);

        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var reading = await services.GetRequiredService<IProcessingBudget>().ReadAsync(ct);
        await output.WriteLineAsync(JsonSerializer.Serialize(reading, JsonOptionsConstants.Default));

        return 0;
    }

    private static async Task<int> EvalSetAsync(
        IServiceProvider services,
        IPostReprocessingBroker reprocessing,
        IReadOnlyDictionary<string, string?> options,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (!VerbArguments.HasOnly(options, "set", "use-case", "sources", "sample", "seed", "expected", "since", "score-fields", "note")
            || options.GetValueOrDefault("set") is not { } set || options.GetValueOrDefault("use-case") is not { } useCase
            || !VerbArguments.TryIds(options, "sources", out var sources) || !VerbArguments.TryInt(options, "sample", 50, out var sample)
            || !VerbArguments.TryInt(options, "seed", 1, out var seed) || !VerbArguments.TrySince(options, out var since))
            return await UsageAsync(error);

        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var result = await reprocessing.BuildEvalSetAsync(new PostEvalSetRequest
        {
            Set = set, UseCase = useCase, ContentSourceIds = sources, Sample = sample, Seed = seed, SinceUtc = since,
            Expected = options.GetValueOrDefault("expected") ?? PostReprocessingConstants.ExpectedEmpty,
            ScoreFields = VerbArguments.Words(options, "score-fields"), Note = options.GetValueOrDefault("note"),
        }, ct);

        if (result is not Result<PostEvalSetModel>.Success { Value: var built })
            return await VerbArguments.RefusedAsync(error, result);

        await output.WriteLineAsync(JsonSerializer.Serialize(built, JsonOptionsConstants.Default));

        return 0;
    }

    private static bool TryOptionalInt(
        IReadOnlyDictionary<string, string?> options,
        string name,
        out int? value)
    {
        value = null;

        if (!options.ContainsKey(name))
            return true;
        if (!VerbArguments.TryInt(options, name, 0, out var parsed))
            return false;

        value = parsed;
        return true;
    }

    private static async Task<int> UsageAsync(TextWriter error)
    {
        await error.WriteLineAsync(Usage);

        return 2;
    }
}
