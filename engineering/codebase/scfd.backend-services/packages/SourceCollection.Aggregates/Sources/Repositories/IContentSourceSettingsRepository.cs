using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content source settings, one row per content source, each with its content source.</summary>
internal interface IContentSourceSettingsRepository : IReadRepository<ContentSourceSettingsEntity, Guid>
{
    /// <summary>Gets the settings of a content source.</summary>
    /// <param name="contentSourceId">The content source's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The settings, or none when the source has no settings row.</returns>
    Task<ContentSourceSettingsEntity?> GetByContentSourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default);

    /// <summary>Gets the content sources among the given ones that have no settings row.</summary>
    /// <param name="contentSourceIds">The content sources' identifiers.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The identifiers without settings; empty when every source has a row.</returns>
    Task<IReadOnlyList<Guid>> GetContentSourceIdsWithoutSettingsAsync(
        IReadOnlyCollection<Guid> contentSourceIds,
        CancellationToken cancellationToken = default);

    /// <summary>Creates the settings of several content sources, or none of them when one row is refused.</summary>
    /// <param name="entities">The detached rows to store.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success, or the validation failure of a row that is invalid, repeated or tracked.</returns>
    Task<Result> CreateRangeAsync(IReadOnlyList<ContentSourceSettingsEntity> entities, CancellationToken cancellationToken = default);

    /// <summary>Updates a source's model processing mode and update time, and no other column.</summary>
    /// <param name="contentSourceId">The content source's identifier.</param>
    /// <param name="modelProcessingModeType">The mode to store.</param>
    /// <param name="updatedAt">The update time to store (UTC).</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success; <c>NotFound</c> without a settings row; a validation failure for an undefined mode.</returns>
    Task<Result> UpdateModelProcessingModeAsync(
        Guid contentSourceId,
        ModelProcessingModeType modelProcessingModeType,
        DateTimeOffset updatedAt,
        CancellationToken cancellationToken = default);
}
