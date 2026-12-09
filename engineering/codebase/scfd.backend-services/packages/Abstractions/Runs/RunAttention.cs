namespace WoW.Two.Sdk.Beta.Be.Scfd.Runs;

/// <summary>Holds the one rule for whether a run needs a person's attention, which <see cref="RunModel.IsAttentionNeeded"/> and
/// the source run filter apply.</summary>
/// <remarks>The store repeats the rule in SQL; a <c>RunBrokerConformance</c> case ties the two over every status and reason.</remarks>
public static class RunAttention
{
    /// <summary>Whether a run needs attention: it failed, it was interrupted, or it stopped partway for a reason other than
    /// the page or item limit it was asked to stop at.</summary>
    /// <param name="status">The run's state.</param>
    /// <param name="completionReason">Why the run stopped; none while it runs or when it never said.</param>
    /// <returns><see langword="true"/> when the run needs attention.</returns>
    public static bool IsMatch(RunStatus status, RunReasonType? completionReason) => status switch
    {
        RunStatus.Failed or RunStatus.Interrupted => true,
        RunStatus.Partial => completionReason is not (RunReasonType.PageLimit or RunReasonType.ItemLimit),
        _ => false,
    };
}
