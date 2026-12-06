namespace Scfd.Application.Media.Models;

/// <summary>Describes the post image presets and the Files connection's configuration state.</summary>
public sealed record PostSourceImagePolicyModel(IReadOnlyList<string> PostPresets, bool HasFilesConfigured);
