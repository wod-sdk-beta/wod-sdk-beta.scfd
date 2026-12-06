using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents one processed post opened in full: the post as the processed list shows it, beside what the list
/// leaves out — the quotes behind each extracted date, price and rental term, and each pass's run.</summary>
/// <remarks>Every tag and the unsure flags already ride in <see cref="Post"/>; a list card only cuts them for room.</remarks>
public sealed record PostSourceProcessedPostDetailsModel
{
    /// <summary>Gets the post with its tags and extraction, exactly as the processed list reads it.</summary>
    public required PostSourceProcessedPostModel Post { get; init; }

    /// <summary>Gets the quotes the extraction answer keeps behind its fields; none without an extraction, or when the
    /// answer stores none.</summary>
    public IReadOnlyList<ProcessedEvidenceModel> Evidence { get; init; } = [];

    /// <summary>Gets each AI pass the post carries, the tags pass first.</summary>
    public IReadOnlyList<ProcessedPassModel> Passes { get; init; } = [];
}

/// <summary>Represents the verbatim quotes an extraction answer keeps behind one field, with how sure the answer is.</summary>
/// <param name="Field">The field's JSON path, as the flags name it: <c>occurrences[0]</c>, <c>prices[1]</c>,
/// <c>registration.opens</c>, <c>registration.deadline</c>, <c>price</c> or <c>rentalTerms.deposit</c>.</param>
/// <param name="Value">The value in short words, for a field the post's extraction summary does not carry (registration
/// dates and rental terms); none for an occurrence or a price, whose value the summary holds.</param>
/// <param name="Certainty">How the answer knows it: <c>stated</c> or <c>estimated</c> for an occurrence, <c>present</c>,
/// <c>absent</c> or <c>conflict</c> for a rental term; none for a price or a registration date.</param>
/// <param name="Quotes">The quotes copied from the post, one per claim.</param>
public sealed record ProcessedEvidenceModel(string Field, string? Value, string? Certainty, IReadOnlyList<string> Quotes);

/// <summary>Represents one AI pass over a post: which pass, how it ended, who answered and the inference it ran as.</summary>
public sealed record ProcessedPassModel
{
    /// <summary>Gets the pass: <c>post-tags</c>, <c>extract-event</c> or <c>extract-listing</c>.</summary>
    [JsonConverter(typeof(KebabCaseEnumConverter<ProcessingPass>))]
    public required ProcessingPass Pass { get; init; }

    /// <summary>Gets the pass's status: <c>done</c>, <c>failed</c> or <c>unavailable</c>.</summary>
    public required ExtractionStatus Status { get; init; }

    /// <summary>Gets why a failed or unavailable pass has no answer.</summary>
    public AiFailureReason? Error { get; init; }

    /// <summary>Gets the AI module's inference id the answer ran as, its run in the inference log; none for a form that
    /// keeps no inference log.</summary>
    public Guid? InferenceId { get; init; }

    /// <summary>Gets who answered: provider, model, prompt version, cost, latency, tokens and when.</summary>
    public required ProcessedAnswerModel Answer { get; init; }

    /// <summary>Gets every attempt the inference log holds for this pass over the post revision the answer is about,
    /// oldest first: failed calls and earlier re-runs beside the attempt whose id is <see cref="InferenceId"/>. Eval
    /// calls are left out. Empty for a rule's answer, or when the host keeps no inference log.</summary>
    public IReadOnlyList<ProcessedAttemptModel> Attempts { get; init; } = [];
}

/// <summary>Represents one model call the inference log keeps for a pass: when it ran, how it ended, what it cost and how
/// long it took.</summary>
public sealed record ProcessedAttemptModel
{
    /// <summary>Gets the inference id, the attempt's row in the inference log.</summary>
    public required Guid Id { get; init; }

    /// <summary>Gets when the call started (UTC).</summary>
    public required DateTimeOffset AtUtc { get; init; }

    /// <summary>Gets the provider, such as <c>anthropic</c>.</summary>
    public required string Provider { get; init; }

    /// <summary>Gets the model id, such as <c>claude-haiku-5-5</c>.</summary>
    public required string Model { get; init; }

    /// <summary>Gets the prompt version the call used.</summary>
    public int PromptVersion { get; init; }

    /// <summary>Gets the call's number within its run, from 1, when the AI module retried it.</summary>
    public int Attempt { get; init; }

    /// <summary>Gets how the call ended.</summary>
    public required AiOutcome Outcome { get; init; }

    /// <summary>Gets the error's kind for a call that did not succeed.</summary>
    public AiErrorKind? ErrorKind { get; init; }

    /// <summary>Gets the provider's or the checks' error message for a call that did not succeed.</summary>
    public string? Error { get; init; }

    /// <summary>Gets the call's cost in micro-USD.</summary>
    public long CostMicroUsd { get; init; }

    /// <summary>Gets whether the route had a price, so <see cref="CostMicroUsd"/> is a real cost rather than zero.</summary>
    public bool IsPriced { get; init; }

    /// <summary>Gets the call's wall-clock time in milliseconds.</summary>
    public long LatencyMs { get; init; }

    /// <summary>Gets the input tokens, cached ones included.</summary>
    public long InputTokens { get; init; }

    /// <summary>Gets the output tokens, reasoning included.</summary>
    public long OutputTokens { get; init; }
}
