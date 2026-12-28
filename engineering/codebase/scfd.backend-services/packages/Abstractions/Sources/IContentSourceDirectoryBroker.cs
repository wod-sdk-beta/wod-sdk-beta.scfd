using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Search;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Integrates SCFD's directory of the sources a caller can choose from.</summary>
public interface IContentSourceDirectoryBroker
{
    /// <summary>Lists the sources that are on and not retired, with their publishers, as search filters.</summary>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The sources, those with no collected post included, and the publishers they are filed under.</returns>
    Task<Result<PostSearchSources>> ListAvailableContentSourcesAsync(CancellationToken cancellationToken = default);
}
