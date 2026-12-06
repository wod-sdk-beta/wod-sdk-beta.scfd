namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery.ReadProjections;

/// <summary>Represents a source's publisher and display name as a preview reads them.</summary>
/// <param name="PostPublisherId">The source's post publisher.</param>
/// <param name="Name">The source's display name, or null.</param>
internal sealed record PreviewPostSourceReadProjection(Guid PostPublisherId, string? Name);
