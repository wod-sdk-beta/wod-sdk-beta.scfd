using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Declares publishers and sources as the startup sync writes them, for test suites and consumers.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Testing/README.md</c>.</remarks>
public interface IContentSourceDeclarer
{
    /// <summary>Declares a publisher; a held key takes the new name, description and logo.</summary>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or a <c>Conflict</c> failure for a name another key holds in any case.</returns>
    Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default);

    /// <summary>Declares a source; a new one starts as stated, a held key takes the new name and read method.</summary>
    /// <param name="registration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or a <c>Conflict</c> failure: unknown publisher, taken address, changed fixed field.</returns>
    Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default);
}
