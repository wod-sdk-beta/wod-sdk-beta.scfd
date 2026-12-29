using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL fragments every read of <c>scfd.runs</c> shares.</summary>
internal static class RunSqlConstants
{
    /// <summary>The columns <see cref="RunMapper"/> reads, in its order.</summary>
    internal const string Columns = "id, pipeline_id, type, status, queued_at, started_at, "
        + "finished_at, discovered, captured, unchanged, failed, pages, requests, bytes, fetch_outcome_type, completion_reason_type, message, new_posts, "
        + "trigger_type, message_key, message_args::text";

    /// <summary>Holds whether a run aliased <c>r</c> finished at least one work item.</summary>
    internal const string HasFinishedWork = "EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state='done')";

    /// <summary>Holds whether a run aliased <c>r</c> did part of its work; a failure then ends it partial.</summary>
    /// <remarks>A listing that was read is no result of a run that captures; it saves an item or fails.</remarks>
    internal const string HasResult = "CASE WHEN r.type IN ('capture','post_follow_up_capture','sweep','link','intake') "
        + "THEN r.captured+r.unchanged>0 ELSE " + HasFinishedWork + " END";

    /// <summary>Holds the outcomes that end a run because the host refused it, as an SQL list.</summary>
    private static readonly string Refusals = string.Join(',', Enum.GetValues<FetchOutcomeType>().Where(WorkCompletion.IsRefusal)
        .Select(outcome => $"'{SnakeCaseEnum<FetchOutcomeType>.ToText(outcome)}'"));

    /// <summary>Holds one run's verdict over a <c>scfd.runs</c> row aliased <c>r</c>: failed, reset or skip.</summary>
    /// <remarks>Saved listings reset a refused preview, catalog pages alone do not; a follow-up of gone items resets.</remarks>
    internal static readonly string Verdict =
        $"""
        CASE
          WHEN r.type NOT IN ('capture','check','refresh','post_preview_capture','post_follow_up_capture')
            OR r.status NOT IN ('completed','partial','failed')
            OR (r.status = 'completed' AND r.completion_reason_type = '{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.NoItems)}') THEN 'skip'
          WHEN r.status = 'completed'
            OR r.captured + r.unchanged + CASE WHEN r.type = 'post_preview_capture' THEN r.discovered ELSE 0 END > 0 THEN 'reset'
          WHEN r.type IN ('capture','post_preview_capture') AND r.fetch_outcome_type IN ({Refusals}) THEN 'failed'
          WHEN {HasResult}
            OR (r.type = 'post_follow_up_capture' AND r.failed = 0 AND {HasFinishedWork}) THEN 'reset'
          WHEN r.status = 'failed' OR r.failed > 0 THEN 'failed'
          ELSE 'skip'
        END
        """;

    /// <summary>Holds <see cref="RunAttention.IsMatch"/> as SQL over an unqualified <c>scfd.runs</c> row.</summary>
    internal static readonly string NeedsAttention = "(status IN ('failed','interrupted') OR (status = 'partial' AND "
        + $"coalesce(completion_reason_type,'') NOT IN ('{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)}','{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.ItemLimit)}')))";
}
