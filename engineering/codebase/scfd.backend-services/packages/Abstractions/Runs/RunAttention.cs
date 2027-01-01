namespace WoD.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the one rule for whether a run needs a person's attention.</summary>
/// <remarks>The store repeats the rule in SQL; a <c>RunBrokerConformance</c> case ties the two.</remarks>
public static class RunAttention
{
    /// <summary>Tells whether a run needs a person's attention.</summary>
    /// <param name="status">The run's state.</param>
    /// <param name="completionReason">Why the run stopped; none while it runs or when it never said.</param>
    /// <returns><see langword="true"/> when the run needs attention.</returns>
    public static bool IsMatch(RunStatus status, RunReasonType? completionReason)
    {
        return status switch
        {
            RunStatus.Failed or RunStatus.Interrupted => true,
            RunStatus.Partial => completionReason is not (RunReasonType.PageLimit or RunReasonType.ItemLimit),
            _ => false,
        };
    }
}
