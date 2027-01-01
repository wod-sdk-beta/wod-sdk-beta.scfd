using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Holds why a model's rental-terms answer is not taken.</summary>
internal static class RentalTermEvidenceTexts
{
    /// <summary>Holds the text for an empty answer.</summary>
    internal static readonly ErrorText AnswerEmpty = new("rental_terms.answer_empty",
        "The model returned an empty answer.");

    /// <summary>Holds the text for an answer that is not the asked document.</summary>
    internal static readonly ErrorText AnswerInvalid = new("rental_terms.answer_invalid",
        "The model returned an invalid rental-terms document.");

    /// <summary>Holds the text for deposit claims the description does not back.</summary>
    internal static readonly ErrorText DepositUnmatched = new("rental_terms.deposit_unmatched",
        "Deposit claims did not match the description.");

    /// <summary>Holds the text for minimum-stay claims the description does not back.</summary>
    internal static readonly ErrorText MinimumStayUnmatched = new("rental_terms.minimum_stay_unmatched",
        "Minimum-stay claims did not match the description.");

    /// <summary>Holds the text for advance-rent claims the description does not back.</summary>
    internal static readonly ErrorText AdvanceRentUnmatched = new("rental_terms.advance_rent_unmatched",
        "Advance-rent claims did not match the description.");

    /// <summary>Holds the text for utilities claims the description does not back.</summary>
    internal static readonly ErrorText UtilitiesUnmatched = new("rental_terms.utilities_unmatched",
        "Utilities claims did not match the description.");
}
