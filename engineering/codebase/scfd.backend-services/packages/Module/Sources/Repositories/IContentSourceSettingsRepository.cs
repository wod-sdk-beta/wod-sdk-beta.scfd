using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Repositories;

/// <summary>Accesses content source settings, one row per content source, each with its content source.</summary>
internal interface IContentSourceSettingsRepository : IReadRepository<ContentSourceSettingsEntity, Guid>,
    ICreateRepository<ContentSourceSettingsEntity>, IUpdateRepository<ContentSourceSettingsEntity>
{
    /// <summary>Gets the settings of a content source.</summary>
    /// <param name="contentSourceId">The content source's identifier.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The settings, or none when the source has no settings row.</returns>
    Task<ContentSourceSettingsEntity?> GetByContentSourceIdAsync(Guid contentSourceId, CancellationToken cancellationToken = default);
}
