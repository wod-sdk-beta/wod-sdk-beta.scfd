namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.Models;

/// <summary>Represents a source's publisher and display name as a preview reads them.</summary>
internal sealed record PreviewPostSourceModel
{
    /// <summary>Gets the source's post publisher.</summary>
    public required Guid PostPublisherId { get; init; }

    /// <summary>Gets the source's display name, or null.</summary>
    public string? Name { get; init; }
}
