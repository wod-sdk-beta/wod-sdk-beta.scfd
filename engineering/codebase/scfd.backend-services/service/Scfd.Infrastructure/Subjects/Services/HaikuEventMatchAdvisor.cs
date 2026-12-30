using System.Text.Json;
using WoD.Sdk.Beta.Be.Ai.Inferences;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

namespace Scfd.Infrastructure.Subjects.Services;

/// <summary>Runs event matching through the shared AI runner, which logs and prices each call.</summary>
/// <param name="runner">The shared AI runner.</param>
/// <param name="model">The model route.</param>
/// <param name="logger">The logger.</param>
internal sealed partial class HaikuEventMatchAdvisor(
    IAiRunner runner,
    AiModelRef model,
    ILogger<HaikuEventMatchAdvisor> logger)
    : IEventMatchAdvisor
{
    internal const string UseCase = "resolve-event-match";

    /// <inheritdoc />
    public async Task<EventMatchDecision?> AdviseAsync(
        EventMatchEvidence evidence,
        Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
        CancellationToken cancellationToken)
    {
        var candidates = await lookup(null, cancellationToken);

        if (candidates.Count == 0)
            return null;

        var response = await runner.RunAsync(new AiRunRequest
        {
            UseCase = UseCase,
            Models = [model.ToString()],
            Variables = new Dictionary<string, string?>
            {
                ["eventFormats"] = PostExtractionDefinitions.EventFormatDefinitions,
                ["evidence"] = JsonSerializer.Serialize(new { post = evidence, candidates }, JsonSerializerOptions.Web),
            },
        }, cancellationToken);

        if (response is not Result<AiRunModel>.Success { Value: { Outcome: AiOutcome.Succeeded, Output: { } output } run })
        {
            LogAnswerNotReceived(model);
            return null;
        }

        var decision = Read(output);
        // The decision is the model's own text, so only a known one reaches the log.
        string? decisionName = decision?.Decision is null or "link" or "review" or "create" ? decision?.Decision : "other";
        int? promptVersion = run.Final?.PromptVersion;
        LogMatchDecided(promptVersion, decisionName);
        return decision;
    }

    private static EventMatchDecision? Read(string output)
    {
        try
        {
            return JsonSerializer.Deserialize<EventMatchDecision>(output, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(EventId = 4006, Level = LogLevel.Debug, Message = "Event matching got no answer from {ModelKey}")]
    private partial void LogAnswerNotReceived(AiModelRef modelKey);

    [LoggerMessage(EventId = 4007, Level = LogLevel.Debug, Message = "Event matching prompt {PromptVersion} returned {Decision}")]
    private partial void LogMatchDecided(int? promptVersion, string? decision);
}
