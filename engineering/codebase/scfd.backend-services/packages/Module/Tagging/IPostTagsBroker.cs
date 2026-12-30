using System.Text.Json;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Runs the Layer 1 <c>post-tags</c> pass: tags a post, stores the answer, writes the tags back.</summary>
public interface IPostTagsBroker
{
    /// <summary>Tags one post now, whatever the queue holds; a dry run calls the model and writes nothing.</summary>
    /// <param name="postId">The post.</param>
    /// <param name="dryRun">Whether to skip storing the answer and the write-back.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The run; a failure for a missing post, a source that refuses AI, or no AI runner.</returns>
    Task<Result<PostTagsRunModel>> RunAsync(
        Guid postId,
        bool dryRun = false,
        CancellationToken cancellationToken = default);

    /// <summary>Queues stored posts whose current title and text have no done answer.</summary>
    /// <remarks>Request 1–100,000 posts. The most recently changed posts are queued first.</remarks>
    /// <param name="request">Which posts.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The number of posts queued or re-armed.</returns>
    Task<Result<int>> BackfillAsync(PostTagsBackfillRequest request, CancellationToken cancellationToken = default);

    /// <summary>Counts answers by status, type, domain and flag, with cost and latency; never post text.</summary>
    /// <param name="sinceUtc">The earliest answer to count; seven days back when omitted.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    Task<Result<PostTagsReportModel>> ReportAsync(DateTimeOffset? sinceUtc = null, CancellationToken cancellationToken = default);

    /// <summary>Claims due queued posts and tags each; the worker calls it on every tick.</summary>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <returns>The number of posts claimed.</returns>
    Task<int> ProcessDueAsync(CancellationToken cancellationToken = default);
}

/// <summary>Represents which stored posts a backfill queues.</summary>
public sealed record PostTagsBackfillRequest
{
    /// <summary>Gets the earliest last change to include; every post when omitted.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets the maximum number of posts to queue.</summary>
    public int Limit { get; init; } = 1000;

    /// <summary>Gets a source the posts must have a link from.</summary>
    public Guid? ContentSourceId { get; init; }
}

/// <summary>Represents one tagging run of a post.</summary>
public sealed record PostTagsRunModel
{
    /// <summary>Gets the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the post revision the answer was computed from.</summary>
    public required int Revision { get; init; }

    /// <summary>Gets how the run ended.</summary>
    public required ExtractionStatus Status { get; init; }

    /// <summary>Gets the reason a run failed or was unavailable.</summary>
    /// <remarks>The reason code uses camelCase, such as <c>schemaInvalid</c>.</remarks>
    public string? Reason { get; init; }

    /// <summary>Gets whether the answer was stored.</summary>
    public bool IsStored { get; init; }

    /// <summary>Gets the revision the write-back created, when the tags changed the post.</summary>
    public int? NewRevision { get; init; }

    /// <summary>Gets the deciding inference's id.</summary>
    public Guid? InferenceId { get; init; }

    /// <summary>Gets the model that answered, <c>{provider}/{model}</c>.</summary>
    public string? Model { get; init; }

    /// <summary>Gets the prompt version used.</summary>
    public int? PromptVersion { get; init; }

    /// <summary>Gets whether the answer came from the AI module's stored inferences.</summary>
    public bool IsFromCache { get; init; }

    /// <summary>Gets the run's cost in micro-USD over every attempt.</summary>
    public long CostMicroUsd { get; init; }

    /// <summary>Gets the validated answer: the stored fields and flags.</summary>
    public JsonElement? Answer { get; init; }
}

/// <summary>Represents the pass's counts since a time, with the use case's cost and latency.</summary>
public sealed record PostTagsReportModel
{
    /// <summary>Gets the earliest answer counted.</summary>
    public required DateTimeOffset SinceUtc { get; init; }

    /// <summary>Gets the answers by status.</summary>
    public required IReadOnlyDictionary<string, long> Statuses { get; init; }

    /// <summary>Gets the done answers by subject type.</summary>
    public required IReadOnlyDictionary<string, long> SubjectTypes { get; init; }

    /// <summary>Gets the done answers by their primary node's domain.</summary>
    public required IReadOnlyDictionary<string, long> Domains { get; init; }

    /// <summary>Gets the flags of done answers by field and proposed value, most frequent first, at most 50.</summary>
    public required IReadOnlyList<PostTagsFlagCount> Flags { get; init; }

    /// <summary>Gets the posts waiting in the queue.</summary>
    public long Queued { get; init; }

    /// <summary>Gets the model attempts the inference log holds since <see cref="SinceUtc"/>.</summary>
    public long? Attempts { get; init; }

    /// <summary>Gets their cost in micro-USD.</summary>
    public long? CostMicroUsd { get; init; }

    /// <summary>Gets the same attempts and cost per model, dearest first.</summary>
    public IReadOnlyList<PostTagsModelCost>? Models { get; init; }

    /// <summary>Gets the 95th percentile attempt latency in milliseconds, over the newest attempts sampled.</summary>
    public long? P95LatencyMs { get; init; }

    /// <summary>Gets the number of attempts in the latency sample.</summary>
    public int LatencySample { get; init; }
}

/// <summary>Represents what one model's attempts cost.</summary>
public sealed record PostTagsModelCost
{
    /// <summary>Gets the model, <c>{provider}/{model}</c>.</summary>
    public required string Model { get; init; }

    /// <summary>Gets its attempts.</summary>
    public required long Attempts { get; init; }

    /// <summary>Gets their cost in micro-USD.</summary>
    public required long CostMicroUsd { get; init; }
}

/// <summary>Represents how often a field was flagged with one proposed value.</summary>
public sealed record PostTagsFlagCount
{
    /// <summary>Gets the flagged field, such as <c>domains</c> or <c>subjectType</c>.</summary>
    public required string Field { get; init; }

    /// <summary>Gets the value the model proposed; none when it proposed nothing.</summary>
    public string? Proposed { get; init; }

    /// <summary>Gets the number of flags.</summary>
    public required long Count { get; init; }
}
