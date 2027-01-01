namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Accesses the source image queue and its private file references.</summary>
internal interface IContentSourceAssetRepository
{
    /// <summary>Queues a favicon job per web source and an image job per new post image of the eligible sources.</summary>
    /// <param name="rules">The media rules the sources declare.</param>
    /// <param name="eligibleContentSourceIds">The sources jobs are queued for; none queues nothing.</param>
    /// <param name="ct">Cancels the write.</param>
    Task QueueMissingAsync(
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> eligibleContentSourceIds,
        CancellationToken ct);
    /// <summary>Claims the next due job of the eligible sources and defers its retry by fifteen minutes.</summary>
    /// <param name="rules">The media rules the sources declare.</param>
    /// <param name="eligibleContentSourceIds">The sources whose jobs may be claimed; none claims nothing.</param>
    /// <param name="ct">Cancels the claim.</param>
    /// <returns>The claimed job, or <see langword="null"/> when none is due.</returns>
    Task<ContentSourceAsset?> ClaimAsync(
        IReadOnlyCollection<ContentSourceMediaRule> rules,
        IReadOnlyCollection<Guid> eligibleContentSourceIds,
        CancellationToken ct);
    /// <summary>Records how an attempt ended: retry time, outcome code, finish time and the bytes uploaded.</summary>
    /// <param name="id">The job that was attempted.</param>
    /// <param name="fileId">The stored file of a finished copy, or <see langword="null"/> for no copy.</param>
    /// <param name="retry">How long until the job is due again.</param>
    /// <param name="outcome">The outcome code of the attempt.</param>
    /// <param name="bytes">The bytes uploaded, or <see langword="null"/> when none were.</param>
    /// <param name="ct">Cancels the write.</param>
    Task FinishAsync(
        Guid id,
        Guid? fileId,
        TimeSpan retry,
        string outcome,
        long? bytes,
        CancellationToken ct);
    /// <summary>Finds the stored file of a copied job, for serving it under its source.</summary>
    /// <param name="contentSourceId">The source the job belongs to.</param>
    /// <param name="assetId">The job to find.</param>
    /// <param name="ct">Cancels the read.</param>
    /// <returns>The file and whether it is the favicon, or <see langword="null"/> when none is copied.</returns>
    Task<(Guid FileId, bool IsFavicon)?> FindAsync(
        Guid contentSourceId,
        Guid assetId,
        CancellationToken ct);
}
