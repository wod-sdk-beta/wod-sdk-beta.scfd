namespace Scfd.Application.Media.Repositories;

/// <summary>Persists the image presets used by source capture.</summary>
public interface IContentSourceImagePolicyRepository
{
    /// <summary>Reads the image presets the instance collects for posts.</summary>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The stored presets.</returns>
    Task<string[]> ReadAsync(CancellationToken ct);
    /// <summary>Replaces the image presets the instance collects for posts.</summary>
    /// <param name="presets">The presets to store.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>The presets as stored.</returns>
    Task<string[]> SaveAsync(string[] presets, CancellationToken ct);
}
