using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Web.ExceptionHandling;

/// <summary>Holds the texts of request values the framework could not bind.</summary>
public static class RequestErrorTexts
{
    /// <summary>Holds the text of a value the request does not carry.</summary>
    public static readonly ErrorText ValueMissing = new("request.value_missing", "A value is required.",
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["ru"] = "Укажите значение.", ["uz"] = "Qiymatni kiriting." });

    /// <summary>Holds the text of a value that is absent or cannot be read as the field's type.</summary>
    public static readonly ErrorText ValueInvalid = new("request.value_invalid", "The value is missing or not valid.",
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ru"] = "Значение не указано или указано неверно.",
            ["uz"] = "Qiymat kiritilmagan yoki noto'g'ri.",
        });
}
