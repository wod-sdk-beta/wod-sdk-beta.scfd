using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Filters and pages the runs of every pipeline of one source, newest queued first. The wire names follow the be
/// SDK's <c>TokenPageApiRequest</c>: <c>pageToken</c> and <c>pageSize</c>.</summary>
public sealed record PostSourceRunQuery
{
    /// <summary>The page size when none is asked for.</summary>
    public const int DefaultPageSize = 30;

    /// <summary>The largest page; a larger size is served at this one.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Gets the pipeline whose runs to keep; none keeps every pipeline of the source.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets whether to keep only the runs that need attention (<see langword="true"/>) or only the others
    /// (<see langword="false"/>); none keeps both. <see cref="RunAttention.IsMatch"/> decides.</summary>
    public bool? IsAttentionNeeded { get; init; }

    /// <summary>Gets the first moment of the half-open range <c>[From, To)</c> the runs finished in; none leaves the range
    /// open below. A range keeps finished runs only, by <c>finished_at</c>, the time the summary's activity grid buckets its
    /// days by, so a grid day read as midnight to midnight UTC lists the runs that day counted.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Gets the end, excluded, of the range <c>[From, To)</c> the runs finished in; none leaves it open above. With
    /// both set, <see cref="From"/> must come before it (<see cref="RunErrors.RangeInvalid"/>).</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Gets the <see cref="PostSourceRunPage.NextPageToken"/> of the previous page; none reads the first page.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the page size, clamped to 1–<see cref="MaxPageSize"/>; none takes <see cref="DefaultPageSize"/>.</summary>
    public int? PageSize { get; init; }
}

/// <summary>One keyset page of a source's runs: the be SDK's <c>TokenPageDto</c> wire shape plus the matching total and the
/// source's run counts over its whole history.</summary>
/// <param name="Items">The runs, newest queued first; the run id, descending, breaks a tie.</param>
/// <param name="PageSize">The page size served, after clamping.</param>
/// <param name="NextPageToken">The token that reads the next page; absent on the last page.</param>
/// <param name="TotalCount">How many runs match the query's filters, across every page.</param>
/// <param name="Counts">The source's runs counted per pipeline over the whole history, whatever the filters.</param>
public sealed record PostSourceRunPage(
    IReadOnlyList<RunModel> Items,
    int PageSize,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextPageToken,
    int TotalCount,
    PostSourceRunCounts Counts);

/// <summary>A source's runs counted over its whole history: in total and per pipeline. A client that learns of one run's
/// change patches that pipeline's entry and sums again, without a recount.</summary>
/// <param name="All">Every run of the source.</param>
/// <param name="NeedsAttention">The runs that need attention.</param>
/// <param name="Pipelines">The same counts for each pipeline of the source, ordered by pipeline id; a pipeline without
/// runs counts zero.</param>
public sealed record PostSourceRunCounts(int All, int NeedsAttention, IReadOnlyList<PostSourceRunPipelineCount> Pipelines)
{
    /// <summary>Sums per-pipeline counts into the source's counts.</summary>
    /// <param name="pipelines">Each pipeline's counts, ordered by pipeline id.</param>
    /// <returns>The source's counts.</returns>
    public static PostSourceRunCounts Of(IReadOnlyList<PostSourceRunPipelineCount> pipelines)
    {
        ArgumentNullException.ThrowIfNull(pipelines);

        return new PostSourceRunCounts(pipelines.Sum(row => row.All), pipelines.Sum(row => row.NeedsAttention), pipelines);
    }

    /// <summary>Counts the runs a query's filters keep.</summary>
    /// <param name="pipelineId">The pipeline filter; none keeps every pipeline.</param>
    /// <param name="isAttentionNeeded">The attention filter; none keeps both.</param>
    /// <returns>The number of matching runs; zero for a pipeline the source does not have.</returns>
    public int Matching(Guid? pipelineId, bool? isAttentionNeeded)
    {
        var rows = pipelineId is { } id ? Pipelines.Where(row => row.PipelineId == id) : Pipelines;

        return isAttentionNeeded switch
        {
            true => rows.Sum(row => row.NeedsAttention),
            false => rows.Sum(row => row.All - row.NeedsAttention),
            null => rows.Sum(row => row.All),
        };
    }
}

/// <summary>One pipeline's runs counted over its whole history.</summary>
/// <param name="PipelineId">The pipeline.</param>
/// <param name="All">Every run of the pipeline.</param>
/// <param name="NeedsAttention">The runs that need attention.</param>
public sealed record PostSourceRunPipelineCount(Guid PipelineId, int All, int NeedsAttention);

/// <summary>Holds the errors of the run reads every form returns alike.</summary>
public static class RunErrors
{
    /// <summary>The <c>messageKey</c> of a page token no page answered with, as the be SDK's <c>PageTokenMapper</c> names it.</summary>
    public const string PageTokenInvalidKey = "PageTokenInvalid";

    /// <summary>Builds the <c>Validation</c> error of a malformed or foreign page token.</summary>
    /// <returns>The error, carrying <c>messageKey</c> <see cref="PageTokenInvalidKey"/> for message translation and, through
    /// <c>problemExtensions</c>, on the HTTP problem a client reads.</returns>
    public static AppError PageTokenInvalid() => AppError.Of(
        AppErrorType.Validation,
        "The page token is not valid; start again from the first page.",
        new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["messageKey"] = PageTokenInvalidKey,
            ["problemExtensions"] = new Dictionary<string, object?>(StringComparer.Ordinal) { ["messageKey"] = PageTokenInvalidKey },
        });

    /// <summary>Builds the <c>Validation</c> error of a <see cref="PostSourceRunQuery"/> whose <c>from</c> is not before its
    /// <c>to</c>.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeInvalid() => AppErrorFactory.Validation("The range's from must come before its to.");

    /// <summary>Tells whether a query's range is empty or reversed: both ends set and <c>from</c> not before <c>to</c>.</summary>
    /// <param name="query">The query.</param>
    /// <returns>Whether every form refuses it with <see cref="RangeInvalid"/>.</returns>
    public static bool IsRangeInvalid(PostSourceRunQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return query.From is { } from && query.To is { } to && from >= to;
    }
}
