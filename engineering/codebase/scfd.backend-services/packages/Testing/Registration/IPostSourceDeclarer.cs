using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Declares publishers and sources as the host's code does, for the test suites and consumers.</summary>
/// <remarks>Described in <c>engineering/codebase/scfd.backend-services/packages/Testing/README.md</c>.</remarks>
public interface IPostSourceDeclarer
{
    /// <summary>Declares a publisher; a taken key, or a name taken in any case, returns that publisher.</summary>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or a <c>Validation</c> failure for a bad name, key or description.</returns>
    Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default);

    /// <summary>Declares a source under a handle unique in its family, filed under the publisher it names.</summary>
    /// <param name="registration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or a <c>Validation</c>, <c>NotFound</c> or <c>Conflict</c> failure.</returns>
    Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default);
}
