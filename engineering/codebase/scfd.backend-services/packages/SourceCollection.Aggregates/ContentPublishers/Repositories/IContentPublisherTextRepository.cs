using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;

/// <summary>Accesses publishers' texts in other languages. A text goes with its publisher.</summary>
internal interface IContentPublisherTextRepository
{
    /// <summary>Gets every stored text.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The texts, in no order.</returns>
    Task<IReadOnlyList<ContentPublisherTextModel>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Makes the stored texts of the given publishers equal to the given ones.</summary>
    /// <param name="contentPublisherIds">The publishers; one without a text here loses its stored ones.</param>
    /// <param name="texts">The texts, one per publisher and language.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    Task ReplaceAsync(
        IReadOnlyCollection<Guid> contentPublisherIds,
        IReadOnlyCollection<ContentPublisherTextModel> texts,
        CancellationToken cancellationToken = default);
}
