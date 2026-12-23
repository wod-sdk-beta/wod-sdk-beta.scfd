using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL fragments every read of <c>scfd.runs</c> shares.</summary>
internal static class RunSqlConstants
{
    /// <summary>The columns <see cref="RunMapper"/> reads, in its order.</summary>
    internal const string Columns = "id, pipeline_id, type, status, queued_at, started_at, "
        + "finished_at, discovered, captured, unchanged, failed, pages, requests, bytes, fetch_outcome_type, completion_reason_type, message, new_posts, "
        + "trigger_type";

    /// <summary>Holds whether a run aliased <c>r</c> finished at least one work item; such a run is not failed.</summary>
    internal const string HasFinishedWork = "EXISTS(SELECT 1 FROM scfd.work_item w WHERE w.run_id=r.id AND w.state='done')";

    /// <summary>Holds <see cref="RunAttention.IsMatch"/> as SQL over an unqualified <c>scfd.runs</c> row.</summary>
    internal static readonly string NeedsAttention = "(status IN ('failed','interrupted') OR (status = 'partial' AND "
        + $"coalesce(completion_reason_type,'') NOT IN ('{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)}','{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.ItemLimit)}')))";
}
