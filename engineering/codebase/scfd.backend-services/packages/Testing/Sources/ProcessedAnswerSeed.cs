using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Sources;

/// <summary>Describes the AI answers a test writes straight into an implementation's store for one post.</summary>
public sealed record ProcessedAnswerSeed
{
    /// <summary>Gets the post, which the store already holds.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the tags answer's status: <c>done</c>, <c>failed</c> or <c>unavailable</c>.</summary>
    public ExtractionStatus Status { get; init; } = ExtractionStatus.Done;

    /// <summary>Gets why a failed or unavailable answer has no tags.</summary>
    public AiFailureReasonType? ErrorType { get; init; }

    /// <summary>Gets whether the pass's queued work is parked, given up until it is queued again.</summary>
    public bool IsParked { get; init; }

    /// <summary>Gets the tries counted against the pass's queued work; no work waits at 0 unless it is parked.</summary>
    public int FailureCount { get; init; }

    /// <summary>Gets the subject type; none for an answer that is not done.</summary>
    public PostSubjectType? SubjectType { get; init; } = PostSubjectType.Event;

    /// <summary>Gets the taxonomy keys the answer kept, the primary one first.</summary>
    public IReadOnlyList<string> Domains { get; init; } = [];

    /// <summary>Gets the open English topics.</summary>
    public IReadOnlyList<string> Topics { get; init; } = [];

    /// <summary>Gets what the post is about.</summary>
    public string? About { get; init; }

    /// <summary>Gets the timeframe; <c>upcoming</c> unless stated.</summary>
    public PostTimeframeType? TimeframeType { get; init; } = PostTimeframeType.Upcoming;

    /// <summary>Gets the English title.</summary>
    public string? TitleEn { get; init; }

    /// <summary>Gets the confidence, 0 to 1.</summary>
    public decimal? Confidence { get; init; }

    /// <summary>Gets the flags.</summary>
    public IReadOnlyList<ProcessedFlagModel> Flags { get; init; } = [];

    /// <summary>Gets the route that answered, <c>{provider}/{model}</c>.</summary>
    public string? Model { get; init; } = "anthropic/claude-haiku-5-5";

    /// <summary>Gets the prompt version that answered.</summary>
    public int? PromptVersion { get; init; } = 1;

    /// <summary>Gets when the answer was stored.</summary>
    public required DateTimeOffset AnsweredAtUtc { get; init; }

    /// <summary>Gets the extraction answer about the same content, when one ran.</summary>
    public ProcessedExtractionSeed? Extraction { get; init; }
}

/// <summary>Describes an extraction answer a test seeds beside a post's tags.</summary>
public sealed record ProcessedExtractionSeed
{
    /// <summary>Gets the use case: <c>extract-event</c> or <c>extract-listing</c>.</summary>
    public ExtractionUseCaseType UseCaseType { get; init; } = ExtractionUseCaseType.ExtractEvent;

    /// <summary>Gets the status: <c>done</c>, <c>failed</c> or <c>unavailable</c>.</summary>
    public ExtractionStatus Status { get; init; } = ExtractionStatus.Done;

    /// <summary>Gets whether the pass's queued work is parked, given up until it is queued again.</summary>
    public bool IsParked { get; init; }

    /// <summary>Gets the tries counted against the pass's queued work; no work waits at 0 unless it is parked.</summary>
    public int FailureCount { get; init; }

    /// <summary>Gets the role.</summary>
    public SubjectRoleType? RoleType { get; init; } = SubjectRoleType.Announcement;

    /// <summary>Gets the event an <c>extract-event</c> answer states.</summary>
    public ProcessedEventSummary? Event { get; init; }

    /// <summary>Gets the listing an <c>extract-listing</c> answer states.</summary>
    public ProcessedListingSummary? Listing { get; init; }

    /// <summary>Gets the quotes the answer keeps behind its fields, as the details read returns them.</summary>
    public IReadOnlyList<ProcessedEvidenceModel> Evidence { get; init; } = [];

    /// <summary>Gets the flags.</summary>
    public IReadOnlyList<ProcessedFlagModel> Flags { get; init; } = [];

    /// <summary>Gets the route that answered.</summary>
    public string? Model { get; init; } = "anthropic/claude-haiku-5-5";

    /// <summary>Gets the prompt version that answered.</summary>
    public int? PromptVersion { get; init; } = 2;
}
