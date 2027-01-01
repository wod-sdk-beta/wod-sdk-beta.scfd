namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Accesses the image presets of source capture and the time images are collected from.</summary>
internal interface IContentSourceImagePolicyRepository
{
    /// <summary>Gets the image presets the instance collects for posts.</summary>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The stored presets.</returns>
    Task<string[]> GetPostPresetsAsync(CancellationToken ct);
    /// <summary>Replaces the image presets the instance collects for posts.</summary>
    /// <param name="presets">The presets to store.</param>
    /// <param name="ct">Cancels the write.</param>
    /// <returns>The presets as stored.</returns>
    Task<string[]> SaveAsync(string[] presets, CancellationToken ct);
    /// <summary>Sets the cutoff of a store that has none yet; images of posts first seen before it are not queued.</summary>
    /// <param name="ct">Cancels the write.</param>
    Task EnsureCutoffAsync(CancellationToken ct);
}
