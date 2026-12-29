using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Errors;

/// <summary>Holds the text of the page size every bounded read takes.</summary>
public static class RequestLimitErrorTexts
{
    /// <summary>Holds the text for a limit outside its bounds.</summary>
    public static readonly ErrorText OutOfRange = ScfdErrorText.Of("request.limit_out_of_range",
        en: "The limit must be between {From} and {To}.",
        ru: "Лимит должен быть от {From} до {To}.",
        uz: "Limit {From} dan {To} gacha bo'lishi kerak.");
}
