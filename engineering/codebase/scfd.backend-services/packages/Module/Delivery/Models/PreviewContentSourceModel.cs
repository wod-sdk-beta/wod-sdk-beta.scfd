namespace WoD.Sdk.Beta.Be.Scfd.Module.Delivery.Models;

/// <summary>Represents a source's publisher and display name as a preview reads them.</summary>
internal sealed record PreviewContentSourceModel
{
    /// <summary>Gets the source's content publisher.</summary>
    public required Guid ContentPublisherId { get; init; }

    /// <summary>Gets the source's display name, or null.</summary>
    public string? Name { get; init; }
}
