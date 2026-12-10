namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Holds the names the spend guard shares with hosts and the passes it gates.</summary>
public static class ProcessingBudgetConstants
{
    /// <summary>The host configuration section of <see cref="ProcessingBudgetOptions"/>.</summary>
    public const string SectionName = "Scfd:Processing:Budget";

    /// <summary>The camelCase reason a gated pass stores instead of a model call at the hard state.</summary>
    public const string ExhaustedReason = "budgetExhausted";
}
