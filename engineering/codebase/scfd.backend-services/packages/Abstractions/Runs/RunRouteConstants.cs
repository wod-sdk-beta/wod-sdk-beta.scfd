namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the HTTP routes of runs and their controls, shared by the service and the client.</summary>
public static class RunRouteConstants
{
    /// <summary>Holds the runs resource.</summary>
    public const string Runs = "api/runs";

    /// <summary>Holds what each step of a run did, under <c>api/runs/{runId}</c>.</summary>
    public const string Steps = "steps";

    /// <summary>Holds a run's cancellation, under <c>api/runs/{runId}</c>.</summary>
    public const string Cancel = "cancel";

    /// <summary>Holds a pipeline's pause, under <c>api/pipelines/{pipelineId}</c>.</summary>
    public const string Pause = "pause";

    /// <summary>Holds the hosts resource.</summary>
    public const string Hosts = "api/hosts";

    /// <summary>Holds the query parameter that names a pipeline.</summary>
    public const string PipelineIdParameter = "pipelineId";

    /// <summary>Holds the query parameter that caps a list.</summary>
    public const string LimitParameter = "limit";

    /// <summary>Holds the query parameter that keeps the runs that need attention, or the others.</summary>
    public const string IsAttentionNeededParameter = "isAttentionNeeded";

    /// <summary>Holds the query parameter that keeps the runs finished at or after a moment.</summary>
    public const string FromParameter = "from";

    /// <summary>Holds the query parameter that keeps the runs finished before a moment.</summary>
    public const string ToParameter = "to";

    /// <summary>Holds the query parameter that continues a page.</summary>
    public const string PageTokenParameter = "pageToken";

    /// <summary>Holds the query parameter that sets a page's size.</summary>
    public const string PageSizeParameter = "pageSize";
}
