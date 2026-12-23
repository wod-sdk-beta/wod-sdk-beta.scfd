using WoD.Sdk.Beta.Be.Scfd.Extraction;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Holds the payload schemas a subscription or a preview may ask for.</summary>
/// <remarks>A misspelled schema would deliver the post form, so an unknown one is refused.</remarks>
internal static class SubscriptionSchemas
{
    /// <summary>Returns why the schema is refused, or null when it is known or left out.</summary>
    /// <param name="schema">The schema as asked; null delivers the post form.</param>
    internal static string? Problem(string? schema) => schema is null or PostEnvelopeConstants.Schema or PostEnvelopeConstants.EventSchema ? null
        : $"The schema is not known; use {PostEnvelopeConstants.Schema} or {PostEnvelopeConstants.EventSchema}.";
}
