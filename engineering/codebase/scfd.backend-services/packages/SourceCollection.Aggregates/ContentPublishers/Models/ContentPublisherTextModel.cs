namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

/// <summary>Represents a publisher's description in one language beside the English one of its row.</summary>
/// <param name="ContentPublisherId">The publisher's id.</param>
/// <param name="Language">The language tag, such as <c>ru</c> or <c>uz-Cyrl</c>.</param>
/// <param name="Description">The description in that language.</param>
internal sealed record ContentPublisherTextModel(
    Guid ContentPublisherId,
    string Language,
    string Description);
