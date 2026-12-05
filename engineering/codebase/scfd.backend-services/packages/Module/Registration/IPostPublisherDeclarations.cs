using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Declares post publishers inside the host; no broker contract or route carries it. The registry files a source
/// that names no publisher with it, and the source provisioners declare theirs with it until a startup sync does.</summary>
internal interface IPostPublisherDeclarations
{
    /// <summary>Declares a publisher of sources; a taken key, or a name taken in any case, returns that publisher
    /// unchanged, the key's holder first.</summary>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher; <c>Validation</c> for a blank or long name, a missing or malformed key or a long
    /// description.</returns>
    Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default);
}
