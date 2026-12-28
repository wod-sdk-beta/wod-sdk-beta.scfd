using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;

/// <summary>Gives operators control over the AI passes: re-runs, their progress and eval sets.</summary>
/// <remarks>Re-runs queue through the passes' own work queue; nothing here calls a model.</remarks>
public interface IPostReprocessingBroker
{
    /// <summary>Queues a re-run, or counts it and estimates its cost without queueing anything (a dry run).</summary>
    /// <remarks>Choose one scope; omit the use cases to run all of them.</remarks>
    /// <param name="request">The scope, filters and use cases.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The run with its counts per use case; a failure for a malformed request or no AI passes.</returns>
    Task<Result<PostRerunModel>> RerunAsync(PostRerunRequest request, CancellationToken cancellationToken = default);

    /// <summary>Reads a re-run with the counts it queued and what of it the queues still hold.</summary>
    /// <param name="runId">The run.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The run's progress; not found for an unknown run.</returns>
    Task<Result<PostRerunStatusModel>> GetRunAsync(Guid runId, CancellationToken cancellationToken = default);

    /// <summary>Reads what of the AI passes waits on an operator, whether or not a re-run ever queued it.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The parked posts of each use case.</returns>
    Task<PostProcessingStatusModel> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a seeded sample of stored posts to an eval set, creating the set when it is missing.</summary>
    /// <remarks>Use a lowercase set key of letters, digits and internal hyphens.</remarks>
    /// <param name="request">The set, the use case, the sources and the sample.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>What was added; a failure for a malformed request, a set of another use case, or no evals.</returns>
    Task<Result<PostEvalSetModel>> BuildEvalSetAsync(PostEvalSetRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Represents a request to re-run post processing.</summary>
public sealed record PostRerunRequest
{
    /// <summary>Gets the use cases to re-run.</summary>
    public IReadOnlyList<string> UseCases { get; init; } = [];

    /// <summary>Gets the identifiers of the posts to re-run.</summary>
    public IReadOnlyList<Guid> PostIds { get; init; } = [];

    /// <summary>Gets the identifiers of the sources whose posts to re-run.</summary>
    public IReadOnlyList<Guid> ContentSourceIds { get; init; } = [];

    /// <summary>Gets whether to include all sources in the scope.</summary>
    public bool ShouldIncludeAllContentSources { get; init; }

    /// <summary>Gets the earliest last change of a post to include; every post when omitted.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets the exclusive upper prompt version for the current answer.</summary>
    public int? PromptBefore { get; init; }

    /// <summary>Gets whether to count and estimate only, queueing nothing.</summary>
    public bool IsDryRun { get; init; }

    /// <summary>Gets who asked for the run, kept on its record.</summary>
    public string? RequestedBy { get; init; }
}

/// <summary>Represents a queued re-run, or a dry run's counts.</summary>
public sealed record PostRerunModel
{
    /// <summary>Gets the run identifier, or null for a dry run.</summary>
    public Guid? RunId { get; init; }

    /// <summary>Gets whether nothing was queued.</summary>
    public required bool IsDryRun { get; init; }

    /// <summary>Gets the scope of the re-run.</summary>
    /// <remarks>The scope is <c>posts</c>, <c>sources</c> or <c>all</c>.</remarks>
    public required string Scope { get; init; }

    /// <summary>Gets the use cases re-run.</summary>
    public required IReadOnlyList<string> UseCases { get; init; }

    /// <summary>Gets the posts queued over every use case; for a dry run, the posts that would be.</summary>
    public long Queued { get; init; }

    /// <summary>Gets the posts skipped over every use case: manual-source, in-flight and not-eligible ones.</summary>
    public long Skipped { get; init; }

    /// <summary>Gets the posts refused over every use case because a source of theirs is <c>off</c>.</summary>
    public long Refused { get; init; }

    /// <summary>Gets the estimated micro-USD cost of the queued posts, over use cases with a cost history.</summary>
    public long? EstimatedCostMicroUsd { get; init; }

    /// <summary>Gets the counts and estimate of each use case, by key.</summary>
    public required IReadOnlyDictionary<string, PostRerunCounts> ByUseCase { get; init; }

    /// <summary>Gets when the run was asked for (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>Gets the AI spend guard's reading beside a dry run's estimate; none for a queued run.</summary>
    public BudgetReading? Budget { get; init; }
}

/// <summary>Represents one use case's share of a re-run.</summary>
public sealed record PostRerunCounts
{
    /// <summary>Gets the posts queued; for a dry run, the posts that would be.</summary>
    public long Queued { get; init; }

    /// <summary>Gets the posts skipped: manual, in-flight and not-eligible ones together.</summary>
    public long Skipped { get; init; }

    /// <summary>Gets the posts of a <c>manual</c> source left out of a run over every source.</summary>
    public long Manual { get; init; }

    /// <summary>Gets the posts a worker holds right now.</summary>
    public long InFlight { get; init; }

    /// <summary>Gets the named posts the use case cannot take: missing, merged, purged, empty or untagged.</summary>
    public long NotEligible { get; init; }

    /// <summary>Gets the posts refused because a source supplying their title or text is <c>off</c>.</summary>
    public long Refused { get; init; }

    /// <summary>Gets the model route the estimate prices: the first configured route of the use case.</summary>
    public string? Model { get; init; }

    /// <summary>Gets the recent cost per post on <see cref="Model"/> in micro-USD; none without history.</summary>
    public long? CostPerPostMicroUsd { get; init; }

    /// <summary>Gets how many posts the cost per post averages, from the last 30 days of production calls.</summary>
    public int CostBasis { get; init; }

    /// <summary>Gets <see cref="Queued"/> × <see cref="CostPerPostMicroUsd"/>, an upper bound.</summary>
    public long? EstimatedCostMicroUsd { get; init; }
}

/// <summary>Represents what of the AI passes waits on an operator.</summary>
public sealed record PostProcessingStatusModel
{
    /// <summary>Gets the posts parked after repeated failures, per use case; zero where there are none.</summary>
    public required IReadOnlyDictionary<string, long> Parked { get; init; }
}

/// <summary>Represents a re-run's record and what of it the queues still hold.</summary>
public sealed record PostRerunStatusModel
{
    /// <summary>Gets the run.</summary>
    public required Guid RunId { get; init; }

    /// <summary>Gets the scope of the re-run.</summary>
    /// <remarks>The scope is <c>posts</c>, <c>sources</c> or <c>all</c>.</remarks>
    public required string Scope { get; init; }

    /// <summary>Gets the use cases re-run.</summary>
    public required IReadOnlyList<string> UseCases { get; init; }

    /// <summary>Gets the prompt version filter, when one was given.</summary>
    public int? PromptBefore { get; init; }

    /// <summary>Gets the since filter, when one was given.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets who asked for the run.</summary>
    public string? RequestedBy { get; init; }

    /// <summary>Gets when the run was asked for (UTC).</summary>
    public required DateTimeOffset CreatedAtUtc { get; init; }

    /// <summary>Gets the counts the run queued with, by use case.</summary>
    public required IReadOnlyDictionary<string, PostRerunCounts> Requested { get; init; }

    /// <summary>Gets the run's rows still queued, by work kind, including the passes that follow.</summary>
    public required IReadOnlyDictionary<string, PostRerunProgress> Remaining { get; init; }

    /// <summary>Gets whether the queues hold nothing of the run any more.</summary>
    public bool IsDone { get; init; }
}

/// <summary>Represents one work kind's rows of a run still in the queue.</summary>
public sealed record PostRerunProgress
{
    /// <summary>Gets the rows waiting for a worker, never tried or due again.</summary>
    public long Waiting { get; init; }

    /// <summary>Gets the rows a worker holds now.</summary>
    public long Running { get; init; }

    /// <summary>Gets the rows whose last attempt failed and that retry after their delay.</summary>
    public long Retrying { get; init; }

    /// <summary>Gets the most frequent last errors of the retrying rows, by code.</summary>
    public IReadOnlyDictionary<string, long> Errors { get; init; } = new Dictionary<string, long>();

    /// <summary>Gets the rows given up after repeated failures, until a post edit or a new run queues them.</summary>
    public long Parked { get; init; }

    /// <summary>Gets the parked posts, the longest queued first, 50 at most.</summary>
    public IReadOnlyList<PostRerunParkedPost> ParkedPosts { get; init; } = [];
}

/// <summary>Represents a post whose pass was given up after repeated failures.</summary>
public sealed record PostRerunParkedPost
{
    /// <summary>Gets the post.</summary>
    public required Guid PostId { get; init; }

    /// <summary>Gets the attempts that failed before the pass was given up.</summary>
    public required int FailureCount { get; init; }

    /// <summary>Gets the last attempt's reason code, such as <c>badRequest</c>.</summary>
    public required string Reason { get; init; }
}

/// <summary>Represents an eval set to fill from stored posts.</summary>
public sealed record PostEvalSetRequest
{
    /// <summary>Gets the evaluation set's key.</summary>
    public required string Set { get; init; }

    /// <summary>Gets the use case the set evaluates.</summary>
    public required string UseCase { get; init; }

    /// <summary>Gets the sources to sample from; every source when none.</summary>
    public IReadOnlyList<Guid> ContentSourceIds { get; init; } = [];

    /// <summary>Gets the requested number of posts to sample.</summary>
    public int Sample { get; init; } = 50;

    /// <summary>Gets the seed for reproducible sampling.</summary>
    public int Seed { get; init; } = 1;

    /// <summary>Gets the source of the evaluation items' initial expected answers.</summary>
    public string Expected { get; init; } = PostReprocessingConstants.ExpectedEmpty;

    /// <summary>Gets the earliest last change of a post to sample; every post when omitted.</summary>
    public DateTimeOffset? SinceUtc { get; init; }

    /// <summary>Gets the answer fields a new set scores; none compares every field the expected answer names.</summary>
    public IReadOnlyList<string> ScoreFields { get; init; } = [];

    /// <summary>Gets a note a new set keeps.</summary>
    public string? Note { get; init; }
}

/// <summary>Represents what filling an eval set did.</summary>
public sealed record PostEvalSetModel
{
    /// <summary>Gets the set key.</summary>
    public required string Set { get; init; }

    /// <summary>Gets the use case the set evaluates.</summary>
    public required string UseCase { get; init; }

    /// <summary>Gets whether the set was created by this call.</summary>
    public bool IsCreated { get; init; }

    /// <summary>Gets the posts the sample drew.</summary>
    public int Sampled { get; init; }

    /// <summary>Gets the items added.</summary>
    public int Added { get; init; }

    /// <summary>Gets the sampled posts already in the set, or whose subject did not resolve.</summary>
    public int Skipped { get; init; }

    /// <summary>Gets the added items' ids.</summary>
    public required IReadOnlyList<Guid> ItemIds { get; init; }
}
