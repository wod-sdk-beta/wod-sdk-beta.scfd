using WoD.Sdk.Beta.Be.Ai.Runs;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a processed post, its extraction evidence and processing runs.</summary>
/// <remarks>Every tag and the unsure flags ride in <see cref="Post"/>; a list card cuts them for room.</remarks>
public sealed record ContentSourceProcessedPostDetailsModel
{
    /// <summary>Gets the post with its tags and extraction, exactly as the processed list reads it.</summary>
    public required ContentSourceProcessedPostModel Post { get; init; }

    /// <summary>Gets the quotes the extraction answer keeps behind its fields; none without an extraction.</summary>
    public IReadOnlyList<ProcessedEvidenceModel> Evidence { get; init; } = [];

    /// <summary>Gets each AI pass the post carries, the tags pass first.</summary>
    public IReadOnlyList<ProcessedPassModel> Passes { get; init; } = [];
}

/// <summary>Represents the verbatim quotes an extraction answer keeps behind one field, and how sure it is.</summary>
/// <param name="Field">The field's JSON path, as the flags name it, such as <c>occurrences[0]</c>.</param>
/// <param name="Value">The value in short words, for a field the summary does not carry; none otherwise.</param>
/// <param name="CertaintyType">How the answer knows it, for an occurrence or a rental term; none otherwise.</param>
/// <param name="Quotes">The quotes copied from the post, one per claim.</param>
public sealed record ProcessedEvidenceModel(
    string Field,
    string? Value,
    string? CertaintyType,
    IReadOnlyList<string> Quotes);

/// <summary>Represents one AI pass over a post: which pass, how it ended, who answered and its inference.</summary>
public sealed record ProcessedPassModel
{
    /// <summary>Gets the pass: <c>post-tags</c>, <c>extract-event</c> or <c>extract-listing</c>.</summary>
    [JsonConverter(typeof(KebabCaseEnumConverter<ProcessingPassType>))]
    public required ProcessingPassType PassType { get; init; }

    /// <summary>Gets the pass's status: <c>done</c>, <c>failed</c> or <c>unavailable</c>.</summary>
    public required ExtractionStatus Status { get; init; }

    /// <summary>Gets why a failed or unavailable pass has no answer.</summary>
    public AiFailureReasonType? ErrorType { get; init; }

    /// <summary>Gets whether SCFD gave the pass up; a new text, re-run or backfill queues it again.</summary>
    public bool IsParked { get; init; }

    /// <summary>Gets the tries counted against the pass's queued work; 0 when nothing waits or nothing failed.</summary>
    public int FailureCount { get; init; }

    /// <summary>Gets the AI inference id the answer ran as; none for a form with no inference log.</summary>
    public Guid? InferenceId { get; init; }

    /// <summary>Gets who answered: provider, model, prompt version, cost, latency, tokens and when.</summary>
    public required ProcessedAnswerModel Answer { get; init; }

    /// <summary>Gets the logged attempts at this pass, oldest first; empty for a rule or without a log.</summary>
    public IReadOnlyList<ProcessedAttemptModel> Attempts { get; init; } = [];
}

/// <summary>Represents a model invocation for a post processing pass.</summary>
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

    /// <summary>Gets whether the route had a price, so <see cref="CostMicroUsd"/> is a real cost, not zero.</summary>
    public bool IsPriced { get; init; }

    /// <summary>Gets the call's wall-clock time in milliseconds.</summary>
    public long LatencyMs { get; init; }

    /// <summary>Gets the input tokens, cached ones included.</summary>
    public long InputTokens { get; init; }

    /// <summary>Gets the output tokens, reasoning included.</summary>
    public long OutputTokens { get; init; }
}
