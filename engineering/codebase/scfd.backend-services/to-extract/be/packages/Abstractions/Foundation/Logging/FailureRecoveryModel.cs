namespace WoD.Sdk.Beta.Be.Foundation.Logging;

/// <summary>Holds what a failure streak held when a success ended it.</summary>
/// <param name="FailureCount">The failures of the streak.</param>
/// <param name="SuppressedCount">The failures among them that were not due to be logged.</param>
/// <param name="Elapsed">The time from the first failure to the success.</param>
public sealed record FailureRecoveryModel(
    int FailureCount,
    int SuppressedCount,
    TimeSpan Elapsed);
