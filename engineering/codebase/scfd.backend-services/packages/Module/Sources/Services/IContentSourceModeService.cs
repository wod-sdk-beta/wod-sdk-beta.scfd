using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

/// <summary>Defines the operator's change of a stored content source's model processing mode.</summary>
internal interface IContentSourceModeService
{
    /// <summary>Updates only the mode and the update time of a source's settings.</summary>
    /// <param name="contentSourceId">The stored source's id.</param>
    /// <param name="modelProcessingModeType">The mode to store.</param>
    /// <param name="cancellationToken">The token that cancels the write.</param>
    /// <returns>Success; <c>NotFound</c> without settings; a validation failure for an undefined mode.</returns>
    Task<Result> UpdateModelProcessingModeAsync(
        Guid contentSourceId,
        ModelProcessingModeType modelProcessingModeType,
        CancellationToken cancellationToken = default);
}
