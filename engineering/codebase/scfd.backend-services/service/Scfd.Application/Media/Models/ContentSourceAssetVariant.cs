namespace Scfd.Application.Media.Models;

/// <summary>Represents which size of a stored image a caller asks for.</summary>
/// <param name="Preset">The image preset, or null for the stored image.</param>
internal sealed record ContentSourceAssetVariant(string? Preset);
