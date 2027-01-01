using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Holds what the rental-terms processors refuse and say about their operations.</summary>
internal static class RentalTermsTexts
{
    /// <summary>Holds the text for a model route this host does not have.</summary>
    internal static readonly ErrorText ModelRouteUnavailable = new("rental_terms.model_route_unavailable",
        "The configured model route is unavailable.");

    /// <summary>Holds the text for a source whose declared model mode keeps models off.</summary>
    internal static readonly ErrorText ModelModeClosed = new("rental_terms.model_mode_closed",
        "Model processing is disabled for this source; its declared model mode opens it.");

    /// <summary>Holds the text for a capture without a description.</summary>
    internal static readonly ErrorText DescriptionMissing = new("rental_terms.description_missing",
        "No description to process.");

    /// <summary>Holds the text for a saved capture without a description.</summary>
    internal static readonly ErrorText SavedDescriptionMissing = new("rental_terms.saved_description_missing",
        "No saved description to process.");

    /// <summary>Holds the text for an earlier answer that still holds.</summary>
    internal static readonly ErrorText AnswerReused = new("rental_terms.answer_reused",
        "Reused the answer to an earlier capture with the same description.");

    /// <summary>Holds the text for a pinned prompt the registry does not hold.</summary>
    internal static readonly ErrorText PromptUnavailable = new("rental_terms.prompt_unavailable",
        "The exact rental-terms prompt and schema are unavailable.");

    /// <summary>Holds the text for a call the spend limit left no room for.</summary>
    internal static readonly ErrorText NoRoomInTime = new("rental_terms.no_room_in_time",
        "The AI spend limit left no room for the call in time; the model was not asked.");

    /// <summary>Holds the text for a spend limit that holds the call back, its reason code in front.</summary>
    internal static readonly ErrorText BudgetExhausted = new("rental_terms.budget_exhausted",
        $"{ProcessingBudgetConstants.ExhaustedReason}: {{refusal}}");

    /// <summary>Holds the text for a run the AI module could not start.</summary>
    internal static readonly ErrorText PinnedModelUnavailable = new("rental_terms.pinned_model_unavailable",
        "The pinned rental-terms prompt or model is unavailable.");

    /// <summary>Holds the text for a call that used another prompt or route.</summary>
    internal static readonly ErrorText InferenceUnpinned = new("rental_terms.inference_unpinned",
        "Inference metadata did not match the pinned prompt and route.");

    /// <summary>Holds the text for a reading that is no OLX rental.</summary>
    internal static readonly ErrorText RentalReadingRequired = new("rental_terms.rental_reading_required",
        "The rental-terms processor requires an OLX rental reading.");

    /// <summary>Holds the text for a stage without a prompt version.</summary>
    internal static readonly ErrorText PromptVersionRequired = new("rental_terms.prompt_version_required",
        "Set a positive rental-terms prompt version.");

    /// <summary>Holds the text for a route that names no provider and model.</summary>
    internal static readonly ErrorText ModelRouteMalformed = new("rental_terms.model_route_malformed",
        "Use a rental-terms model route in provider/model format.");

    /// <summary>Holds the text for a route the host does not offer for rental terms.</summary>
    internal static readonly ErrorText ModelRouteNotConfigured = new("rental_terms.model_route_not_configured",
        "Select a configured rental-terms model route.");

    /// <summary>Holds the text for a host without the AI runner or the prompt registry.</summary>
    internal static readonly ErrorText RunnerUnavailable = new("rental_terms.runner_unavailable",
        "The shared AI runner or prompt registry is unavailable for rental terms.");

    /// <summary>Holds the text for an answer outside the schema.</summary>
    internal static readonly ErrorText AnswerOffSchema = new("rental_terms.answer_off_schema",
        "The model answer did not match the rental-terms schema.");

    /// <summary>Holds the text for a provider that refused the call.</summary>
    internal static readonly ErrorText ProviderRefused = new("rental_terms.provider_refused",
        "The provider refused rental-terms processing.");

    /// <summary>Holds the text for a provider that is not set up.</summary>
    internal static readonly ErrorText ProviderUnavailable = new("rental_terms.provider_unavailable",
        "The configured rental-terms provider is unavailable.");

    /// <summary>Holds the text for a provider that limited the call's rate.</summary>
    internal static readonly ErrorText ProviderRateLimited = new("rental_terms.provider_rate_limited",
        "The provider rate-limited rental-terms processing.");

    /// <summary>Holds the text for a model request that took too long.</summary>
    internal static readonly ErrorText ProviderTimedOut = new("rental_terms.model_timed_out",
        "The rental-terms model request timed out.");

    /// <summary>Holds the text for any other failure of the provider.</summary>
    internal static readonly ErrorText ProviderFailed = new("rental_terms.provider_failed",
        "The provider could not complete rental-terms processing.");

    /// <summary>Holds the text for a failure followed by the call it came from.</summary>
    internal static readonly ErrorText WithInference = new("rental_terms.with_inference",
        "{reason} AI inference {inference}.");
}
