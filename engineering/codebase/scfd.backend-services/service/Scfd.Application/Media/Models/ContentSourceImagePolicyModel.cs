namespace Scfd.Application.Media.Models;

/// <summary>Represents the post image preset selection and Files configuration state.</summary>
public sealed record ContentSourceImagePolicyModel(IReadOnlyList<string> PostPresets, bool HasFilesConfigured);
