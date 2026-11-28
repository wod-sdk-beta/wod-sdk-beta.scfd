using SCFD.Domain.Media.Models;

namespace SCFD.Application.Media.Repositories;

/// <summary>Persists the source image queue and its private file references.</summary>
public interface ISourceAssetRepository
{
    Task QueueMissingAsync(IReadOnlyCollection<SourceMediaRule> rules, CancellationToken ct);
    Task<SourceAsset?> ClaimAsync(IReadOnlyCollection<SourceMediaRule> rules, CancellationToken ct);
    Task FinishAsync(Guid id, Guid? fileId, TimeSpan retry, string outcome, long? bytes, CancellationToken ct);
    Task<(Guid FileId, bool Favicon)?> FindAsync(Guid sourceId, Guid assetId, CancellationToken ct);
}
