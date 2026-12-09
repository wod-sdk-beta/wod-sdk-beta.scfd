using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Holds the SQL fragments every read of <c>scfd.runs</c> shares.</summary>
internal static class RunSqlConstants
{
    /// <summary>The columns <see cref="RunMapper"/> reads, in its order.</summary>
    internal const string Columns = "id, pipeline_id, type, status, queued_at, started_at, "
        + "finished_at, discovered, captured, unchanged, failed, pages, requests, bytes, fetch_outcome_type, completion_reason_type, message, new_posts, "
        + "trigger_type";

    /// <summary>Holds <see cref="RunAttention.IsMatch"/> over a <c>scfd.runs</c> row, unqualified: failed, interrupted, or
    /// partial for a reason other than the page or item limit. A <c>RunBrokerConformance</c> case ties the two.</summary>
    internal static readonly string NeedsAttention = "(status IN ('failed','interrupted') OR (status = 'partial' AND "
        + $"coalesce(completion_reason_type,'') NOT IN ('{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.PageLimit)}','{SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.ItemLimit)}')))";
}
