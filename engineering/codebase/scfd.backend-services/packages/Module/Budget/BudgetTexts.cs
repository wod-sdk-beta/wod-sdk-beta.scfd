using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Holds what the spend guard says when it holds a model call back.</summary>
internal static class BudgetTexts
{
    /// <summary>Holds the text for a spend that could not be read.</summary>
    internal static readonly ErrorText SpendUnread = new("ai_budget.spend_unread",
        "The AI spend could not be read from the inference log, so model calls are held back; check the AI module's database.");

    /// <summary>Holds the text for a window whose spend limit is reached.</summary>
    internal static readonly ErrorText LimitReached = new("ai_budget.limit_reached",
        $"The AI spend limit for this window is reached ({{spentUsd}} of {{limitUsd}} USD); raise {ProcessingBudgetConstants.SectionName}:LimitUsd or wait for the next window.");
}
