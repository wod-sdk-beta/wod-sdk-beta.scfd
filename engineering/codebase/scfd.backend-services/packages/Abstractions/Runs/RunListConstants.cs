namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the bounds of <see cref="IRunBroker.GetAllAsync"/>.</summary>
public static class RunListConstants
{
    /// <summary>Holds how many runs of each pipeline <c>GET api/runs</c> answers when the request names no limit.</summary>
    public const int DefaultLimit = 50;

    /// <summary>Holds the largest number of runs of each pipeline one read answers.</summary>
    public const int MaxLimit = 200;

    /// <summary>Holds the largest number of pipelines one read names; naming none reads every pipeline.</summary>
    public const int MaxNamedPipelines = 100;
}
