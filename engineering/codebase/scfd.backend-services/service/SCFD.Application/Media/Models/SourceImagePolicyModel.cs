namespace SCFD.Application.Media.Models;

/// <summary>Describes the post image presets and the Files connection's configuration state.</summary>
public sealed record SourceImagePolicyModel(IReadOnlyList<string> PostPresets, bool FilesConfigured);
