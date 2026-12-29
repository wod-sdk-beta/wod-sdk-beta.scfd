using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Budget;

/// <summary>Holds what the spend guard says when it holds a model call back.</summary>
internal static class BudgetTexts
{
    /// <summary>Holds the text for a spend that could not be read.</summary>
    internal static readonly ErrorText SpendUnread = ScfdErrorText.Of("ai_budget.spend_unread",
        en: "The AI spend could not be read from the inference log, so model calls are held back; check the AI module's database.",
        ru: "Не удалось прочитать расходы на ИИ из журнала вызовов, поэтому вызовы модели отложены; проверьте базу данных модуля ИИ.",
        uz: "AI xarajatlarini chaqiruvlar jurnalidan o'qib bo'lmadi, shuning uchun model chaqirilmayapti; AI moduli ma'lumotlar bazasini tekshiring.");

    /// <summary>Holds the text for a window whose spend limit is reached.</summary>
    internal static readonly ErrorText LimitReached = ScfdErrorText.Of("ai_budget.limit_reached",
        en: $"The AI spend limit for this window is reached ({{spentUsd}} of {{limitUsd}} USD); raise {ProcessingBudgetConstants.SectionName}:LimitUsd or wait for the next window.",
        ru: $"Лимит расходов на ИИ за этот период исчерпан ({{spentUsd}} из {{limitUsd}} USD); увеличьте {ProcessingBudgetConstants.SectionName}:LimitUsd или дождитесь следующего периода.",
        uz: $"Bu davr uchun AI xarajatlari limitiga yetildi (sarflandi: {{spentUsd}} USD, limit: {{limitUsd}} USD); {ProcessingBudgetConstants.SectionName}:LimitUsd qiymatini oshiring yoki keyingi davrni kuting.");
}
