using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Holds why a model's rental-terms answer is not taken.</summary>
internal static class RentalTermEvidenceTexts
{
    /// <summary>Holds the text for an empty answer.</summary>
    internal static readonly ErrorText AnswerEmpty = ScfdErrorText.Of("rental_terms.answer_empty",
        en: "The model returned an empty answer.",
        ru: "Модель вернула пустой ответ.",
        uz: "Model bo'sh javob qaytardi.");

    /// <summary>Holds the text for an answer that is not the asked document.</summary>
    internal static readonly ErrorText AnswerInvalid = ScfdErrorText.Of("rental_terms.answer_invalid",
        en: "The model returned an invalid rental-terms document.",
        ru: "Модель вернула некорректные данные об условиях аренды.",
        uz: "Model ijara shartlari bo'yicha noto'g'ri ma'lumot qaytardi.");

    /// <summary>Holds the text for deposit claims the description does not back.</summary>
    internal static readonly ErrorText DepositUnmatched = ScfdErrorText.Of("rental_terms.deposit_unmatched",
        en: "Deposit claims did not match the description.",
        ru: "Сведения о залоге не соответствуют описанию.",
        uz: "Garov puli haqidagi ma'lumotlar tavsifga mos kelmadi.");

    /// <summary>Holds the text for minimum-stay claims the description does not back.</summary>
    internal static readonly ErrorText MinimumStayUnmatched = ScfdErrorText.Of("rental_terms.minimum_stay_unmatched",
        en: "Minimum-stay claims did not match the description.",
        ru: "Сведения о минимальном сроке аренды не соответствуют описанию.",
        uz: "Eng qisqa ijara muddati haqidagi ma'lumotlar tavsifga mos kelmadi.");

    /// <summary>Holds the text for advance-rent claims the description does not back.</summary>
    internal static readonly ErrorText AdvanceRentUnmatched = ScfdErrorText.Of("rental_terms.advance_rent_unmatched",
        en: "Advance-rent claims did not match the description.",
        ru: "Сведения о предоплате не соответствуют описанию.",
        uz: "Oldindan to'lov haqidagi ma'lumotlar tavsifga mos kelmadi.");

    /// <summary>Holds the text for utilities claims the description does not back.</summary>
    internal static readonly ErrorText UtilitiesUnmatched = ScfdErrorText.Of("rental_terms.utilities_unmatched",
        en: "Utilities claims did not match the description.",
        ru: "Сведения о коммунальных услугах не соответствуют описанию.",
        uz: "Kommunal to'lovlar haqidagi ma'lumotlar tavsifga mos kelmadi.");
}
