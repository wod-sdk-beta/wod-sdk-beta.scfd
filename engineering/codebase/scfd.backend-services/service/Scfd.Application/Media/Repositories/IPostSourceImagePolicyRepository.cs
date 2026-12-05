namespace Scfd.Application.Media.Repositories;

/// <summary>Persists the image presets used by source capture.</summary>
public interface IPostSourceImagePolicyRepository
{
    Task<string[]> ReadAsync(CancellationToken ct);
    Task<string[]> SaveAsync(string[] presets, CancellationToken ct);
}
