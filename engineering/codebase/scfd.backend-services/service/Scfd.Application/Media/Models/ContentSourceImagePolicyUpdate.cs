namespace Scfd.Application.Media.Models;

/// <summary>Represents the request body for setting post image presets.</summary>
/// <param name="PostPresets">The selected presets. An empty selection preserves the original images.</param>
public sealed record ContentSourceImagePolicyUpdate(IReadOnlyList<string>? PostPresets);
