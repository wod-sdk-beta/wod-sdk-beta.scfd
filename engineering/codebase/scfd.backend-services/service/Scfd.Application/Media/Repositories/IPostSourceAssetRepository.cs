using Scfd.Domain.Media.Models;

namespace Scfd.Application.Media.Repositories;

/// <summary>Persists the source image queue and its private file references.</summary>
public interface IPostSourceAssetRepository
{
    Task QueueMissingAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct);
    Task<PostSourceAsset?> ClaimAsync(IReadOnlyCollection<PostSourceMediaRule> rules, CancellationToken ct);
    Task FinishAsync(Guid id, Guid? fileId, TimeSpan retry, string outcome, long? bytes, CancellationToken ct);
    Task<(Guid FileId, bool IsFavicon)?> FindAsync(Guid postSourceId, Guid assetId, CancellationToken ct);
}
