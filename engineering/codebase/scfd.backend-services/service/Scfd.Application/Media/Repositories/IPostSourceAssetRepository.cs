using Scfd.Domain.Media.Models;

namespace Scfd.Application.Media.Repositories;

/// <summary>Persists the source image queue and its private file references.</summary>
public interface IPostSourceAssetRepository
{
    /// <summary>Queues a favicon job per eligible web source and an image job per collected post image not yet queued.</summary>
    /// <param name="rules">The media rules the sources declare, each limiting its source's images per post and naming its image domains.</param>
    /// <param name="ct">Cancels the write.</param>
    Task QueueMissingAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct);
    /// <summary>Claims the next due job and defers its retry by fifteen minutes, so one worker holds it at a time.</summary>
    /// <param name="rules">The media rules the sources declare, used to check that the job's image is still within its post's limit.</param>
    /// <param name="ct">Cancels the claim.</param>
    /// <returns>The claimed job, or <see langword="null"/> when none is due.</returns>
    Task<PostSourceAsset?> ClaimAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct);
    /// <summary>Records how an attempt ended: the retry time, the outcome code (used by the copy worker), when it finished
    /// and, for a copy, the bytes uploaded.</summary>
    /// <param name="id">The job that was attempted.</param>
    /// <param name="fileId">The stored file for a finished copy, or <see langword="null"/> when the attempt did not copy.</param>
    /// <param name="retry">How long until the job is due again.</param>
    /// <param name="outcome">The outcome code of the attempt.</param>
    /// <param name="bytes">The bytes uploaded, or <see langword="null"/> when none were.</param>
    /// <param name="ct">Cancels the write.</param>
    Task FinishAsync(Guid id, Guid? fileId, TimeSpan retry, string outcome, long? bytes, CancellationToken ct);
    /// <summary>Finds the stored file of a copied job, for serving it under its source.</summary>
    /// <param name="postSourceId">The source the job belongs to.</param>
    /// <param name="assetId">The job to find.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The file and whether it is the source's favicon, or <see langword="null"/> when the job is unknown or not yet copied.</returns>
    Task<(Guid FileId, bool IsFavicon)?> FindAsync(Guid postSourceId, Guid assetId, CancellationToken ct);
}
