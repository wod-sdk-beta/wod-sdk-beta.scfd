using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Declares publishers and sources as the host's code does, for the conformance suites and a consumer's tests: no
/// contract member or route registers a source, so each implementation reaches its own declaration.</summary>
/// <remarks>The module's tests wrap its internal declarations, the client's tests the in-process service host's, and the fake
/// implements it.</remarks>
public interface IPostSourceDeclarer
{
    /// <summary>Declares a publisher; a taken key, or a name taken in any case, returns that publisher, the key's holder
    /// first.</summary>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher; <c>Validation</c> for a blank or long name, a missing or malformed key or a long
    /// description.</returns>
    Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default);

    /// <summary>Declares a source under a handle no other source of its family holds, filed under the publisher it names.</summary>
    /// <param name="registration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source; <c>Validation</c> for a missing publisher, a malformed handle, an authority outside 0–100, an
    /// unknown retention class or check policy, or a malformed capability policy, <c>NotFound</c> for a publisher no code
    /// declared, <c>Conflict</c> for a taken handle.</returns>
    Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default);
}
