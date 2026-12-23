using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Represents a query for a page of a source's pipeline runs.</summary>
public sealed record ContentSourceRunQuery
{
    /// <summary>Holds the default number of runs per page.</summary>
    public const int DefaultPageSize = 30;

    /// <summary>Holds the maximum number of runs per page.</summary>
    public const int MaxPageSize = 100;

    /// <summary>Gets the pipeline whose runs to keep; none keeps every pipeline of the source.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the attention filter: true keeps runs needing attention, false the rest, none both.</summary>
    public bool? IsAttentionNeeded { get; init; }

    /// <summary>Gets the optional inclusive lower bound of run completion times.</summary>
    public DateTimeOffset? From { get; init; }

    /// <summary>Gets the optional exclusive upper bound of run completion times.</summary>
    public DateTimeOffset? To { get; init; }

    /// <summary>Gets the previous page's <see cref="ContentSourceRunPage.NextPageToken"/>; none reads the first.</summary>
    public string? PageToken { get; init; }

    /// <summary>Gets the requested page size, clamped to 1 through <see cref="MaxPageSize"/>.</summary>
    public int? PageSize { get; init; }
}

/// <summary>Represents a page of a source's runs and its run counts.</summary>
/// <param name="Items">The runs, newest queued first; the run id, descending, breaks a tie.</param>
/// <param name="PageSize">The page size served, after clamping.</param>
/// <param name="NextPageToken">The token that reads the next page; absent on the last page.</param>
/// <param name="TotalCount">How many runs match the query's filters, across every page.</param>
/// <param name="Counts">The source's runs counted per pipeline over the whole history, whatever the filters.</param>
public sealed record ContentSourceRunPage(
    IReadOnlyList<RunModel> Items,
    int PageSize,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NextPageToken,
    int TotalCount,
    ContentSourceRunCounts Counts);

/// <summary>Represents a source's all-time run counts in total and by pipeline.</summary>
/// <param name="All">Every run of the source.</param>
/// <param name="NeedsAttention">The runs that need attention.</param>
/// <param name="Pipelines">The counts per pipeline, ordered by pipeline id; one without runs counts zero.</param>
public sealed record ContentSourceRunCounts(int All, int NeedsAttention, IReadOnlyList<ContentSourceRunPipelineCount> Pipelines)
{
    /// <summary>Sums per-pipeline counts into the source's counts.</summary>
    /// <param name="pipelines">Each pipeline's counts, ordered by pipeline id.</param>
    /// <returns>The source's counts.</returns>
    public static ContentSourceRunCounts Of(IReadOnlyList<ContentSourceRunPipelineCount> pipelines)
    {
        ArgumentNullException.ThrowIfNull(pipelines);

        return new ContentSourceRunCounts(pipelines.Sum(row => row.All), pipelines.Sum(row => row.NeedsAttention), pipelines);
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

/// <summary>Represents a pipeline's all-time run counts.</summary>
/// <param name="PipelineId">The pipeline.</param>
/// <param name="All">Every run of the pipeline.</param>
/// <param name="NeedsAttention">The runs that need attention.</param>
public sealed record ContentSourceRunPipelineCount(Guid PipelineId, int All, int NeedsAttention);

/// <summary>Holds the errors of the run reads every form returns alike.</summary>
public static class RunErrors
{
    /// <summary>Holds the SDK message key for an invalid page token.</summary>
    public const string PageTokenInvalidKey = "PageTokenInvalid";

    /// <summary>Builds the <c>Validation</c> error of a malformed or foreign page token.</summary>
    /// <returns>The error, keyed <see cref="PageTokenInvalidKey"/> for translation and the HTTP problem.</returns>
    public static AppError PageTokenInvalid() => AppError.Of(
        AppErrorType.Validation,
        "The page token is not valid; start again from the first page.",
        new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["messageKey"] = PageTokenInvalidKey,
            ["problemExtensions"] = new Dictionary<string, object?>(StringComparer.Ordinal) { ["messageKey"] = PageTokenInvalidKey },
        });

    /// <summary>Builds the <c>Validation</c> error of a range whose <c>from</c> is not before its <c>to</c>.</summary>
    /// <returns>The error.</returns>
    public static AppError RangeInvalid() => AppErrorFactory.Validation("The range's from must come before its to.");

    /// <summary>Tells whether a query's range is empty or reversed: <c>from</c> is not before <c>to</c>.</summary>
    /// <param name="query">The query.</param>
    /// <returns>Whether every form refuses it with <see cref="RangeInvalid"/>.</returns>
    public static bool IsRangeInvalid(ContentSourceRunQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);

        return query.From is { } from && query.To is { } to && from >= to;
    }

    /// <summary>Builds the <c>Validation</c> error of a list outside <see cref="RunListConstants"/>' bounds.</summary>
    /// <param name="pipelineCount">How many distinct pipelines the call names; zero reads every pipeline.</param>
    /// <param name="limit">How many runs of each pipeline the call asks for.</param>
    /// <returns>The error, or null when the call is within the bounds.</returns>
    public static AppError? ListInvalid(int pipelineCount, int limit) =>
        limit is < 1 or > RunListConstants.MaxLimit
            ? AppErrorFactory.Validation($"Limit must be between 1 and {RunListConstants.MaxLimit}.")
            : pipelineCount > RunListConstants.MaxNamedPipelines
                ? AppErrorFactory.Validation($"Name at most {RunListConstants.MaxNamedPipelines} pipelines, or none to read them all.")
                : null;
}
