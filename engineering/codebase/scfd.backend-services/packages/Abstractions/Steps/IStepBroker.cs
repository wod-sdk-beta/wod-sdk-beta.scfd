namespace WoD.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Executes one step of one adapter — the broker a source adapter implements per step.</summary>
/// <remarks>Report a challenge, block or rate limit, never retry it; return an outcome instead of throwing.</remarks>
public interface IStepBroker
{
    /// <summary>Gets the key of the adapter the step belongs to.</summary>
    string AdapterKey { get; }

    /// <summary>Gets the step's key within its adapter.</summary>
    string StepKey { get; }

    /// <summary>Gets the operations this broker may perform, in execution order.</summary>
    IReadOnlyList<string> OperationKeys => [];

    /// <summary>Gets whether a serial capture may resume this work item after the host's rate-limit cooldown.</summary>
    bool ShouldResumeAfterRateLimit => false;

    /// <summary>Executes the step for one claimed item.</summary>
    /// <param name="item">The claimed item.</param>
    /// <param name="context">The client, renderer and detectors for the claim.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The step's outcome, captures, follow-up targets, link evidence and resource usage.</returns>
    Task<StepResult> ExecuteAsync(
        StepItem item,
        IStepContext context,
        CancellationToken cancellationToken = default);
}
